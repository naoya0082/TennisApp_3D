using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;
using TennisApp.Shots;
using TennisApp.Rules;

public class Opponent : MonoBehaviour {
	
	public float speed;
	public float turnSpeed;
	public Animator anim;
	public Transform head;
	public Transform lookAt;
	public ParticleSystem moveParticles;
	public Transform ball;
	public Animator arrow;

	public float force;
	public float upForce;
	public Transform player;
	public float moveRange;
	public Transform servePoint;
	public AudioSource hitAudio;
	public RandomPitch randomPitch;
	
	public bool notRotating;
	
	//directly follow ball rather then using the target position
	public bool followBall;

	[Header("Tennis rules AI")]
	//chance that a rally shot is mis-hit long or wide
	public float rallyErrorChance = 0.1f;
	//chance of misjudging a ball that is going out and playing it anyway
	public float playOutBallChance = 0.15f;
	//horizontal serve speeds and landing error (std dev, metres)
	public float firstServeSpeed = 17f;
	public float secondServeSpeed = 13f;
	public float firstServeScatter = 0.45f;
	public float secondServeScatter = 0.3f;
	public float serveHeight = 2.6f;
	
	Vector3 target;
	
	bool right;
	bool moving;
	
	bool justHit;
	
	float lastDist;
	Vector3 serveStart;
	
	float rotation;
	
    void Start(){
		moveParticles.Stop();
		serveStart = servePoint.position;
    }

    void Update(){
		//check if character should move
		Move();
    }
	
	void LateUpdate(){
		//look at the opponent
		head.LookAt(lookAt.position);
		
		//keep the serve position in the same place after moving bones
		Vector3 pos = serveStart;
		pos.x = transform.position.x;
		servePoint.position = pos;
	}
	
	void Move(){
		//either move to the target, or directly follow the ball x position
		if(target == Vector3.zero)
			return;
		
		float dist = Vector3.Distance(transform.position, target);
		moving = dist > 0.1f;
		
		if(moving){
			if(!followBall || ball == null){
				transform.position = Vector3.MoveTowards(transform.position, target, Time.deltaTime * speed);
			}
			else{
				Vector3 pos = transform.position;
				bool move = ball.GetComponent<Ball>().GetLastHit();
				Vector3 ballTarget = move ? new Vector3(ball.position.x, pos.y, pos.z) : pos;
				transform.position = Vector3.MoveTowards(transform.position, ballTarget, Time.deltaTime * speed);
			}

			right = target.x > transform.position.x;
		}
		
		if(anim.GetBool("Right") != right)
			anim.SetBool("Right", right);
		
		if(!moving){
			rotation = 0;
			
			if(moveParticles.isPlaying)
				moveParticles.Stop();
		}
		else{
			if(right){
				rotation = 91;
			}
			else{
				rotation = -90;
			}
			
			if(!moveParticles.isPlaying)
				moveParticles.Play();
		}
		
		//update the animator value to display the correct animation
		anim.SetBool("Moving", moving);
		
		if(notRotating)
			return;
		
		//rotate character based on movement
		Vector3 rot = transform.eulerAngles;
		rot.y = rotation;
		
		transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(rot), Time.deltaTime * turnSpeed);
	}
	
	void OnTriggerEnter(Collider other){
		//shoot the ball on trigger enter (when ball enters the opponent box)
		if(!other.gameObject.CompareTag("Ball") || justHit)
			return;

		Ball ballScript = other.gameObject.GetComponent<Ball>();

		//tennis rules: can't play your own shot, a dead ball, or a serve before it has bounced
		if(ballScript == null || !ballScript.CanBeHitBy(false))
			return;

		//a ball that hasn't bounced yet and is flying out: let it go (and win the point), most of the time
		if(!ballScript.FirstBounceInBounds() && WillLandOut(other.attachedRigidbody) && Random.value >= playOutBallChance)
			return;

		BallTrajectoryModifier mod = other.gameObject.GetComponent<BallTrajectoryModifier>();
		if(mod != null && mod.enabled && mod.currentType == ShotType.Hammer){
			if(Random.value < 0.2f){
				anim.SetTrigger("Hit right");
				return;
			}
		}

		float xDistance = Mathf.Abs(transform.position.x - other.gameObject.transform.position.x);

		if(xDistance > 1.3f){
			if(Random.Range(0, 2) == 0)
				anim.SetTrigger("Hit right");

			return;
		}
		
		StartCoroutine(JustHit());
		
		anim.SetTrigger("Hit right");
		HitBall(false, null);
		
		Target targetController = GetComponentInChildren<Target>();
		
		if(targetController != null){
			targetController.Hit();
			
			GameObject.FindObjectOfType<GameManager>().AddBonus();
		}
	}

	//predict where a ball in flight touches the court and whether that is outside the opponent's singles court
	static bool WillLandOut(Rigidbody rb){
		if(rb == null || rb.isKinematic) return false;
		Vector3 p = rb.position;
		Vector3 v = rb.linearVelocity;
		float g = Mathf.Abs(Physics.gravity.y);
		float h = p.y - 0.19f;
		if(g < 0.0001f || h <= 0f) return false;
		float t = (v.y + Mathf.Sqrt(v.y * v.y + 2f * g * h)) / g;
		Vector3 land = p + new Vector3(v.x, 0f, v.z) * t;
		return !TennisCourt.InSinglesCourt(land, Side.Opponent);
	}
	
	//shoot the ball in a random direction and update the ball and the player
	public void HitBall(bool noFlame, Transform spawnPosition){
		Rigidbody rb = ball.GetComponent<Rigidbody>();
		Ball ballScript = ball.GetComponent<Ball>();

		if(ballScript.flames.activeSelf && !noFlame)
			return;

		randomPitch.Set();
		hitAudio.Play();

		Vector3 random = new Vector3(Random.Range(-moveRange, moveRange), 0, player.position.z);

		//now and then the CPU mis-hits: long or wide, and the umpire will call it out
		bool wideError = false;
		if(Random.value < rallyErrorChance){
			if(Random.value < 0.5f){
				random.z = TennisCourt.PlayerBaselineZ + Random.Range(0.35f, 1.4f);
			}
			else{
				float side = Random.value < 0.5f ? -1f : 1f;
				random.x = side * (TennisCourt.SinglesHalfWidth + Random.Range(0.35f, 1.2f));
				wideError = true;
			}
		}

		ballScript.SetLastHit(false);

		//the player runs to the ball, but doesn't chase one that is clearly going out wide
		if(!wideError)
			player.GetComponent<Player>().SetTarget(new Vector3(random.x, player.position.y, player.position.z));

		ball.position = spawnPosition == null ? servePoint.position : spawnPosition.position;

		//Aim so the ball lands at `random` (target on ground). Fixed-velocity hits were overshooting
		//the player's baseline because they ignored the distance to the target.
		Vector3 startPos = ball.position;
		Vector3 horizDelta = new Vector3(random.x - startPos.x, 0f, random.z - startPos.z);
		float horizDist = horizDelta.magnitude;
		float g = Mathf.Abs(Physics.gravity.y);
		if(g < 0.0001f) g = 9.81f;
		float vy = upForce;
		float flightTime = (vy + Mathf.Sqrt(vy * vy + 2f * g * Mathf.Max(0f, startPos.y))) / g;
		float horizSpeed = horizDist / Mathf.Max(0.0001f, flightTime);
		Vector3 horizDir = horizDelta.sqrMagnitude > 0.0001f ? horizDelta.normalized : Vector3.forward;

		rb.isKinematic = false;
		rb.linearVelocity = horizDir * horizSpeed + Vector3.up * vy;
	}

	//where the opponent tosses the ball for a serve
	public Vector3 ServeStartPosition(){
		Vector3 p = servePoint.position;
		p.x = transform.position.x;
		p.y = serveHeight;
		return p;
	}

	//serve into the player's diagonal service box; first serves are faster and riskier than second serves
	public void ServeBall(bool deuceCourt, bool secondServe){
		randomPitch.Set();
		hitAudio.Play();

		Rigidbody rb = ball.GetComponent<Rigidbody>();
		Ball ballScript = ball.GetComponent<Ball>();

		Vector3 start = ServeStartPosition();
		ball.position = start;
		rb.position = start;

		float depth = secondServe ? Random.Range(0.5f, 0.75f) : Random.Range(0.7f, 0.92f);
		float width = Random.Range(0.15f, 0.85f);
		Vector3 aim = TennisCourt.ServiceBoxPoint(Side.Player, deuceCourt, depth, width);

		float scatter = secondServe ? secondServeScatter : firstServeScatter;
		Vector3 landing = aim + new Vector3(Gaussian() * scatter * 0.8f, 0f, Gaussian() * scatter);
		landing.y = 0.19f;

		float g = Mathf.Abs(Physics.gravity.y);
		float speed = (secondServe ? secondServeSpeed : firstServeSpeed) + Random.Range(-1.5f, 1.5f);

		//slow down until the serve clears the net comfortably (slower serves arc higher)
		Vector3 v = Ballistics.VelocityForLanding(start, landing, speed, g);
		for(int i = 0; i < 8 && Ballistics.HeightAtNet(start, v, g) < TennisCourt.NetHeight + 0.3f; i++){
			speed *= 0.9f;
			v = Ballistics.VelocityForLanding(start, landing, speed, g);
		}

		rb.isKinematic = false;
		rb.linearVelocity = v;
		ballScript.SetServe(false, deuceCourt);

		//the receiver moves to where the ball will cross their baseline area
		float dz = landing.z - start.z;
		float x = start.x + (landing.x - start.x) * (player.position.z - start.z) / dz;
		player.GetComponent<Player>().SetTarget(new Vector3(x, player.position.y, player.position.z));
	}

	static float Gaussian(){
		float u1 = 1f - Random.value;
		float u2 = Random.value;
		return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
	}
	
	//make sure we don't hit twice at the same time
	public IEnumerator JustHit(){
		justHit = true;
		
		yield return new WaitForSeconds(1f);
		
		justHit = false;
	}
	
	//set move target
	public void SetTarget(Vector3 pos){
		this.target = pos;
	}
	
	//play the arrow animation
	public void TriggerArrow(){
		arrow.SetTrigger("Play");
	}
}
