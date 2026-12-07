using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;
using TennisApp.Shots;
using TennisApp.Effects;
using TennisApp.UI;
using TennisApp.Rules;

public class Player : MonoBehaviour {
	
	public float speed;
	public float turnSpeed;
	public float ballRange;
	public float force;
	public float upForce;
	public float moveRange;
	public float powerbarSpeedMin;
	public float powerbarSpeedMax;
	public float powerbarMaxSlowdown;
	public float ballMoveSpeed;
	
	public Animator anim;
	public Transform head;
	public Transform lookAt;
	public ParticleSystem moveParticles;
	public Transform ball;
	public Animator indicator;
	public Animator rangeCircle;
	public Image indicatorFill;
	public Transform opponent;
	public Transform ballPosition;
	
	[HideInInspector]
	public Animator comboLabel;
	
	[HideInInspector]
	public Text comboNumberLabel;
	public AudioSource hitAudio;
	public AudioSource fireBallAudio;
	public RandomPitch randomPitch;
	
	[HideInInspector]
	public Animator swipeLabel;
	
	[HideInInspector]
	public Animator shootTip;
	public Transform arrowHolder;
	public Animator playerArrow;
	
	[HideInInspector]
	public Animator startPanel;
	
	[HideInInspector]
	public GameObject gamePanel;
	
	[HideInInspector]
	public GameObject scoreTexts;
	
	[HideInInspector]
	public GameObject matchLabel;
	public Transform racket;
	public GameObject brokenRacket;
	public Animator diamondEffect;
	
	[HideInInspector]
	public CameraMovement cameraMovement;
	public EncouragingText encouragingTexts;
	
	public float maxDragTime;
	public float dragDistance;
	public float swipeSensitivity;

	[Header("Serve (tennis rules)")]
	//horizontal serve speed at an empty / full power bar (scaled by force / 14)
	public float serveSpeedMin = 13f;
	public float serveSpeedMax = 21f;
	//random landing error (std dev, metres) at an empty / almost full power bar; a perfect bar (>95%) is accurate
	public float serveScatterMin = 0.12f;
	public float serveScatterMax = 0.55f;
	public float servePerfectScatter = 0.06f;
	//aim point inside the service box: 0 = net, 1 = service line
	public float serveAimDepth = 0.78f;
	//how far (metres) a sideways swipe moves the aim; swipe too far sideways and the serve goes wide
	public float serveSwipeToX = 1.0f;

	[Header("Rally shots (tennis rules)")]
	//how far sideways the racket reaches; balls further away (e.g. going out wide) can't be played
	public float reachX = 1.8f;
	//landing distance past the net for a well-timed shot (the singles half court is ~7m deep)
	public float rallyDepthMin = 4.2f;
	public float rallyDepthMax = 5.9f;
	//hitting the ball further than this in front of you (z distance) pushes the shot long...
	public float rallySweetSpot = 2.2f;
	//...by this many metres per metre too early: very early hits go out
	public float earlyHitDepthPenalty = 1.3f;
	//how far sideways a swipe may aim; past the singles sideline (4.9) the shot is out
	public float rallyMaxAimX = 5.6f;
	public float dropShotDepthMin = 1.2f;
	public float dropShotDepthMax = 2.2f;
	
	bool showBar;
	
	int swipeLabelCount;
	
	Vector3 startPos;
	Vector3 startVelocity;
	float startTime;
	
	float powerbarSpeed;
	
	bool right;
	bool moving;
	
	bool buttonRight;
	bool buttonLeft;
	
	float lastDist;
	float delta;
	
	bool max;
	
	float lastFillAmount;
	
	Vector3 target;
	
	bool canShoot;
	
	float rotation;
	
	bool shoot = true;

	public float defUpForce;

	const float TENSION_PER_HIT = 0.20f;
	float tension;
	GestureRecognizer recognizer = new GestureRecognizer();
	SpecialMoveHUD hud;

	GameManager manager;
	
    void Start(){
		//initialize the manager, game panel, range, power bar and particles
		manager = GameObject.FindObjectOfType<GameManager>();
		defUpForce = this.upForce;

		hud = SpecialMoveHUD.GetOrCreate();
		tension = 0f;
		hud.SetReady(false);

		gamePanel.SetActive(false);
		
        rangeCircle.SetBool("Show", false);
		moveParticles.Stop();
		
		powerbarSpeed = Random.Range(powerbarSpeedMin, powerbarSpeedMax);
		
		//at the start of the game, show the tournament number instead of the match scores
		if(scoreTexts != null){
			scoreTexts.SetActive(false);
		
			int tournament = PlayerPrefs.GetInt("Tournament") + 1;
			matchLabel.GetComponent<Text>().text = "Tournament #" + tournament;
		}
    }

    void Update(){
		//check if the player should move on the x axis
		Move();
		
		//show the indicator and zoom towards the player
		if(showBar){
			if(!indicator.GetBool("Active")){
				indicator.SetBool("Active", true);
				
				indicatorFill.fillAmount = 0;
				delta = 1f;	

				cameraMovement.Zoom(true);
			}
			
			//also update the bar to go up and down
			float fillSpeed = indicatorFill.fillAmount < 0.2f ? 0.2f : indicatorFill.fillAmount;
				
			if(indicatorFill.fillAmount > 0.95f && delta > 0){
				fillSpeed /= powerbarMaxSlowdown;
			}
			
			if(indicatorFill.fillAmount > 0.8f && !max)
				StartCoroutine(PowerBarMax());
				
			indicatorFill.fillAmount += Time.deltaTime * powerbarSpeed * delta * fillSpeed;
				
			if((delta < 0 && indicatorFill.fillAmount < 0.03f) || (delta > 0 && indicatorFill.fillAmount > 0.99f))				
				delta *= -1f;
		}
		else{
			//disable the bar if it should not be shown
			if(indicator.GetBool("Active"))
				indicator.SetBool("Active", false);
		}
		
		if(ball == null && !showBar)
			return;
		
		//check if the ball is in range
		CheckBallRange();
		
		//check if we can shoot
		if(rangeCircle.GetBool("Show"))
			Shoot();

#if UNITY_EDITOR
		if(DebugAutoPlay)
			AutoPlay();
#endif
    }
	
	//look at opponent
	void LateUpdate(){
		head.LookAt(lookAt.position);
	}
	
	//check if we can hit the ball (tennis rules: not your own shot, and a serve must bounce first)
	void CheckBallRange(){
		bool hittable = false;

		if(!showBar && ball != null){
			Ball ballScript = ball.GetComponent<Ball>();
			float zDistance = Mathf.Abs(transform.position.z - ball.position.z);
			float xDistance = Mathf.Abs(transform.position.x - ball.position.x);
			hittable = zDistance < ballRange && xDistance <= reachX && ballScript != null && ballScript.CanBeHitBy(true);
		}

		if(showBar || hittable){
			CanHitBall();
		}
		else if(rangeCircle.GetBool("Show")){
			rangeCircle.SetBool("Show", false);
		}
	}
	
	//if the ball is close enough, show the range circle and for the first match show a label that tells the player to swipe
	void CanHitBall(){
		if(rangeCircle.GetBool("Show"))
			return;
		
		rangeCircle.SetBool("Show", true);
		
		if(PlayerPrefs.GetInt("Match") == 0 && !showBar && swipeLabelCount < 3){
			swipeLabel.SetTrigger("Play");
			
			swipeLabelCount++;
		}
	}
	
	//move left and right towards the target and update animations accordingly
	void Move(){
		if(target == Vector3.zero)
			return;
		
		float dist = Vector3.Distance(transform.position, target);
		moving = dist > 0.1f && !rangeCircle.GetBool("Show");
		
		if(moving){
			transform.position = Vector3.MoveTowards(transform.position, target, Time.deltaTime * speed);
			right = target.x < transform.position.x;
		}
		
		if(anim.GetBool("Right") != right)
			anim.SetBool("Right", right);
		
		if(!moving){
			rotation = 180;
		
			if(moveParticles.isPlaying)
				moveParticles.Stop();
		}
		else{
			if(right){
				rotation = -90;
			}
			else{
				rotation = 91;
			}
		
			if(!moveParticles.isPlaying)
				moveParticles.Play();
		}
		
		anim.SetBool("Moving", moving);
		
		Vector3 rot = transform.eulerAngles;
		rot.y = rotation;
		
		transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(rot), Time.deltaTime * turnSpeed);
	}
	
	//checks for swipe motion to see if we want to shoot the ball
	void Shoot(){
		
		Vector3 currentPos = Input.mousePosition;
		
		if(Input.GetMouseButtonDown(0) && shoot){
			canShoot = true;

			if(showBar){
				lastFillAmount = indicatorFill.fillAmount;
			}
			else{
				lastFillAmount = -1;
			}

			startPos = currentPos;
			startTime = Time.time;

			recognizer.Reset();
			recognizer.Sample(new Vector2(currentPos.x, currentPos.y), Time.time);

			if(ball != null){
				startVelocity = ball.GetComponent<Rigidbody>().linearVelocity;

				ball.GetComponent<Rigidbody>().isKinematic = true;
			}
		}
		else if(Input.GetMouseButton(0) && canShoot){

			recognizer.Sample(new Vector2(currentPos.x, currentPos.y), Time.time);

			if(Time.time - startTime > maxDragTime){
				ResetShot();
			}
			else if(Vector3.Distance(startPos, currentPos) > dragDistance){
				Hit(currentPos);
			}
		}
		else if(Input.GetMouseButtonUp(0) && canShoot){
			ResetShot();
		}
	}
	
	//reset if swipe wasn't correct
	void ResetShot(){
		canShoot = false;
				
		if(lastFillAmount < 0){
			ball.GetComponent<Rigidbody>().isKinematic = false;
			ball.GetComponent<Rigidbody>().linearVelocity = startVelocity;
		}
	}
	
	//show an animation on the power indicator so if flashes
	IEnumerator PowerBarMax(){
		max = true;
		indicator.SetTrigger("Max");
		
		yield return new WaitForSeconds(0.3f);
		
		max = false;
	}
	
	//hit the ball
	void Hit(Vector3 currentPos){
		bool isServe = lastFillAmount >= 0;

		ShotType resolved = ShotType.Normal;
		if(tension >= 1f){
			resolved = recognizer.Resolve(isServe, dragDistance);
			ShotParams check = ShotDatabase.Get(resolved);
			if((isServe && check.isRallyOnly) || (!isServe && check.isServeOnly)){
				resolved = ShotType.Normal;
			}
		}
		ShotParams sp = ShotDatabase.Get(resolved);
		bool isSpecial = resolved != ShotType.Normal;

		if(isSpecial){
			tension = 0f;
			hud.SetReady(false);
			hud.Show(sp.displayName, sp.trailColor);
		}

		if(!isServe){
			anim.SetTrigger("Hit right");

			randomPitch.Set();
			hitAudio.Play();
		}
		else{
			manager.Serve(true);
			cameraMovement.Zoom(false);

			showBar = false;
		}

		int max = 2 + PlayerPrefs.GetInt("Bonus max");

		//for the last diamond in the bonus level, break the player racket
		if(manager.bonus && manager.bonusDiamonds >= max){
			racket.gameObject.SetActive(false);
			Instantiate(brokenRacket, racket.position, racket.rotation);
		}

		//initialize the camera movement and score label
		if(!cameraMovement.enabled){
			cameraMovement.enabled = true;

			startPanel.SetTrigger("Hide");
			gamePanel.SetActive(true);

			if(scoreTexts != null){
				scoreTexts.SetActive(true);
				matchLabel.SetActive(false);
			}
		}

		//use the swipe to check the ball direction
		float difference = currentPos.x - startPos.x;
		float xPos = swipeSensitivity * -difference;
		xPos = Mathf.Clamp(xPos, -rallyMaxAimX, rallyMaxAimX);

		Vector3 random = new Vector3(xPos, 0, opponent.position.z);

		Rigidbody rb = ball.GetComponent<Rigidbody>();
		Ball ballScript = ball.GetComponent<Ball>();

		//for a serve the ball is marked (and the receiver told where to go) when it's actually struck, in ServeAnim
		Vector3 landing = random;
		if(!isServe){
			landing = RallyLanding(xPos, resolved);
			ballScript.SetLastHit(true);
			opponent.GetComponent<Opponent>().SetTarget(PredictCrossing(ball.position, landing, opponent.position));
			arrowHolder.LookAt(landing);
		}

		playerArrow.SetTrigger("Show");

		float effForce = force * sp.forceMul;

		//check if this is the serve, or if we're just hitting the ball during the game and set the ball velocity
		if(!isServe){
			//un-kinematic the ball BEFORE setting velocity: Unity 6 (PhysX 5) ignores velocity
			//assignments on a kinematic body, which left the ball dead in the air on every return.
			rb.isKinematic = false;

			//aim the ball at the landing spot (pace = force), lifting it until it clears the net
			rb.linearVelocity = RallyVelocity(rb.position, landing, effForce);

			if(isSpecial){
				ballScript.ApplySpecial(resolved, landing);
				StartCoroutine(HitStop.Run(sp.hitStopSec));
			}

			tension = Mathf.Min(1f, tension + TENSION_PER_HIT);
			hud.SetReady(tension >= 1f);
		}
		else{
			//serve: aim into the diagonal service box; a sideways swipe moves the aim towards the lines
			bool deuce = manager.ServeToDeuceCourt;
			Vector3 aim = TennisCourt.ServiceBoxPoint(Side.Opponent, deuce, serveAimDepth, 0.5f);
			aim.x += swipeSensitivity * -difference * serveSwipeToX;
			arrowHolder.LookAt(aim);

			StartCoroutine(ServeAnim(rb, deuce, aim, lastFillAmount > 0.8f, resolved));

			canShoot = false;
			StartCoroutine(DisableShooting());

			return;
		}

		canShoot = false;

		StartCoroutine(cameraMovement.Shake(sp.shakeDur, sp.shakeAmp));

		StartCoroutine(DisableShooting());
	}
	
	//serve animation showing the popup text and screenshake
	IEnumerator ServeAnim(Rigidbody rb, bool deuce, Vector3 aim, bool powerShot, ShotType serveType){
		anim.SetTrigger(powerShot || serveType != ShotType.Normal ? "Power serve" : "Serve");

		yield return new WaitForSeconds(0.28f);

		if(rb == null) yield break;

		ShotParams sp = ShotDatabase.Get(serveType);
		bool isSpecial = serveType != ShotType.Normal;

		//power bar → pace; more pace = less control, unless the bar was stopped at the top (perfect)
		float fill = Mathf.Clamp01(lastFillAmount);
		float scatter = fill > 0.95f ? servePerfectScatter : Mathf.Lerp(serveScatterMin, serveScatterMax, fill);
		Vector3 landing = aim + new Vector3(Gaussian() * scatter * 0.8f, 0f, Gaussian() * scatter);
		landing.y = 0.19f; //ball centre height when it touches the court

		float speed = Mathf.Lerp(serveSpeedMin, serveSpeedMax, fill) * (force / 14f) * sp.forceMul;
		float g = Mathf.Abs(Physics.gravity.y);

		//un-kinematic before setting velocity (see Hit): Unity 6 ignores velocity on a kinematic body.
		rb.isKinematic = false;
		rb.linearVelocity = Ballistics.VelocityForLanding(rb.position, landing, speed, g);

		Ball ballScript = rb.GetComponent<Ball>();
		if(ballScript != null){
			ballScript.SetServe(true, deuce);

			if(isSpecial){
				ballScript.ApplySpecial(serveType, landing);
				StartCoroutine(HitStop.Run(sp.hitStopSec));
			}
		}

		//the receiver runs to where the ball will cross their baseline area
		Opponent opp = opponent.GetComponent<Opponent>();
		opp.SetTarget(PredictCrossing(rb.position, landing, opponent.position));

		encouragingTexts.ShowText(lastFillAmount);

		if(lastFillAmount > 0.95f && !manager.bonus){
			diamondEffect.SetTrigger("Play");
			PlayerPrefs.SetInt("Diamonds", PlayerPrefs.GetInt("Diamonds") + 1);
		}

		randomPitch.Set();
		hitAudio.Play();

		StartCoroutine(cameraMovement.Shake(sp.shakeDur, sp.shakeAmp));
	}

	//Where a rally shot lands: a timed hit goes deep into the opponent's court; hitting the ball
	//far in front of you (too early) sends it long, and a wide swipe can put it past the sideline.
	Vector3 RallyLanding(float aimX, ShotType type){
		float depth;
		if(type == ShotType.DropShot){
			depth = Random.Range(dropShotDepthMin, dropShotDepthMax);
		}
		else{
			depth = Random.Range(rallyDepthMin, rallyDepthMax);
			float contactGap = ball == null ? 0f : Mathf.Abs(transform.position.z - ball.position.z);
			if(contactGap > rallySweetSpot)
				depth += (contactGap - rallySweetSpot) * earlyHitDepthPenalty;
		}
		return new Vector3(aimX, 0.19f, TennisCourt.NetZ - depth);
	}

	static Vector3 RallyVelocity(Vector3 from, Vector3 landing, float speed){
		float g = Mathf.Abs(Physics.gravity.y);
		Vector3 v = Ballistics.VelocityForLanding(from, landing, speed, g);
		for(int i = 0; i < 8 && Ballistics.HeightAtNet(from, v, g) < TennisCourt.NetHeight + 0.35f; i++){
			speed *= 0.9f;
			v = Ballistics.VelocityForLanding(from, landing, speed, g);
		}
		return v;
	}

	//x where a ball travelling from `from` through `through` (ground) passes the receiver's z
	static Vector3 PredictCrossing(Vector3 from, Vector3 through, Vector3 receiver){
		float dz = through.z - from.z;
		float x = Mathf.Abs(dz) < 0.001f ? through.x : from.x + (through.x - from.x) * (receiver.z - from.z) / dz;
		return new Vector3(x, receiver.y, receiver.z);
	}

	static float Gaussian(){
		float u1 = 1f - Random.value;
		float u2 = Random.value;
		return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
	}
	
	//stop shooting for .7 seconds
	IEnumerator DisableShooting(){
		shoot = false;
		
		yield return new WaitForSeconds(.7f);
		
		shoot = true;
	}
	
	//show flames on the ball and play fire ball audio
	public void ComboDone(Ball ballScript){
		if(ballScript != null){
			ballScript.Flames();
			fireBallAudio.Play();
		}
	}
	
	//set target for the player character (done by the opponent)
	public void SetTarget(Vector3 pos){
		this.target = pos;
	}

	//put the player on a spot right away (serve / return position between points)
	public void PlaceAt(Vector3 pos){
		transform.position = pos;
		this.target = pos;
	}

#if UNITY_EDITOR
	//Editor-only bot that serves and returns on its own, to exercise the rules (Tools/Tennis/Auto Play).
	//kept in SessionState so it survives the domain reload when entering play mode
	public static bool DebugAutoPlay {
		get { return UnityEditor.SessionState.GetBool("Tennis.AutoPlay", false); }
		set { UnityEditor.SessionState.SetBool("Tennis.AutoPlay", value); }
	}
	float autoServeAt = -1f;
	float autoHitDistance = 2f;

	void AutoPlay(){
		if(showBar){
			if(autoServeAt < 0f) autoServeAt = Time.time + Random.Range(0.4f, 1.4f);
			if(Time.time < autoServeAt || !shoot) return;
			autoServeAt = -1f;
			lastFillAmount = indicatorFill.fillAmount;
			AutoSwipe(Random.Range(-30f, 30f));
			return;
		}

		if(ball == null || !shoot || !rangeCircle.GetBool("Show")) return;
		float zDistance = Mathf.Abs(transform.position.z - ball.position.z);
		if(zDistance > autoHitDistance) return;

		lastFillAmount = -1f;
		AutoSwipe(Random.Range(-35f, 35f));
		autoHitDistance = Random.Range(0.3f, ballRange);
	}

	void AutoSwipe(float dx){
		startPos = Vector3.zero;
		startTime = Time.time;
		recognizer.Reset();
		Hit(new Vector3(dx, dragDistance, 0f));
		canShoot = false;
	}
#endif
	
	//enable or disable the power bar
	public void SetBar(bool active){
		showBar = active;
	}
	
	public void Left(bool down){
		buttonLeft = down;
	}
	
	public void Right(bool down){
		buttonRight = down;
	}
}
