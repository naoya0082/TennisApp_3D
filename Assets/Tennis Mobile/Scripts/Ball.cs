using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TennisApp.Shots;
using TennisApp.Rules;

//What the umpire calls when a ball's flight ends.
public enum BallCall {
	Fault,        //serve missed the service box (or didn't clear the net)
	Let,          //serve touched the net and landed in the correct box: replay the serve
	Out,          //rally ball landed outside the singles court: hitter loses
	Net,          //ball didn't get over the net: hitter loses
	DoubleBounce, //ball bounced in, receiver didn't return it before the 2nd bounce: hitter wins
	FireBall      //power-up: player always wins the point
}

public class Ball : MonoBehaviour {

	public Rigidbody rb;
	public GameObject ballEffect;
	public float offset;
	public Animator circle;
	public GameObject flames;
	public Material flameMat;
	public Animator anim;
	public GameObject brokenFloor;
	public GameObject wrongSideEffect;

	[HideInInspector]
	public bool inactive;

	[HideInInspector]
	public Player player;

	//a ball nobody has touched for this long is dead (stuck on the net, rolled away...)
	const float DEAD_BALL_SECONDS = 6f;
	const float MIN_FLIGHT_BEFORE_BOUNCE = 0.12f;

	bool playerHit;
	bool isServe;
	bool serveToDeuceCourt;
	bool hasBeenHit;
	bool touchedNet;
	int groundBounceCount;
	bool pointResolved;
	bool firstBounceInBounds;
	int lastBounceFrame = -1;
	float lastHitTime;

	BallTrajectoryModifier trajectoryMod;
	GameManager manager;

    void Start(){
		flames.SetActive(false);
		GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj)
        {
			player = playerObj.GetComponent<Player>();
        }

		manager = GameObject.FindObjectOfType<GameManager>();

		trajectoryMod = GetComponent<BallTrajectoryModifier>();
		if(trajectoryMod == null){
			trajectoryMod = gameObject.AddComponent<BallTrajectoryModifier>();
		}
    }

    void Update(){
		//pause the circle indicator whenever the ball floats in a fixed position
        if(circle.GetBool("Paused") != rb.isKinematic)
			circle.SetBool("Paused", rb.isKinematic);

		//dead ball: fell off the world, got stuck on the net or rolled away without a decision
		bool fellOff = transform.position.y < -10;
		bool timedOut = hasBeenHit && !rb.isKinematic && Time.time - lastHitTime > DEAD_BALL_SECONDS;
		if((fellOff || timedOut) && hasBeenHit && !pointResolved && !inactive){
			if(firstBounceInBounds)  Resolve(BallCall.DoubleBounce);
			else if(isServe)         Resolve(BallCall.Fault);
			else if(TennisCourt.SideOf(transform.position) == HitterSide) Resolve(BallCall.Net);
			else                     Resolve(BallCall.Out);
		}

		if (fellOff)
			Destroy(this.gameObject);
    }

	Side HitterSide { get { return playerHit ? Side.Player : Side.Opponent; } }
	Side ReceiverSide { get { return playerHit ? Side.Opponent : Side.Player; } }

	//on collision, check what we hit and judge the bounce
	void OnCollisionEnter(Collision other){

		if(player != null)
			player.upForce = player.defUpForce;

		if (!other.gameObject.CompareTag("Ground"))
			return;

		if(trajectoryMod != null) trajectoryMod.NotifyGroundHit();

		if(inactive || pointResolved || !hasBeenHit) return;

		//A ball struck while touching the ground (or teleported to the racket) still reports that old
		//contact in the next physics step. It isn't a bounce of the new shot, so ignore it.
		if(Time.time - lastHitTime < MIN_FLIGHT_BEFORE_BOUNCE) return;

		//Multiple ground colliders (court floor + lines + service zones) can fire OnCollisionEnter
		//in the same physics frame for one physical bounce. Count them as one.
		if(Time.frameCount == lastBounceFrame) return;
		lastBounceFrame = Time.frameCount;

		//power-up fire ball: unreturnable, but only if it actually lands in the opponent's court
		if (flames.activeSelf && groundBounceCount == 0 && TennisCourt.InSinglesCourt(transform.position, ReceiverSide)){
			Instantiate(brokenFloor, transform.position - Vector3.up * offset * 4, brokenFloor.transform.rotation);
			Resolve(BallCall.FireBall);
			Destroy(gameObject);
			return;
		}

		groundBounceCount++;
		Vector3 pos = transform.position;

		if(groundBounceCount == 1){
			JudgeFirstBounce(pos);
		}
		else if(firstBounceInBounds){
			//2nd bounce after a good 1st bounce → the receiver failed to return it
			Resolve(BallCall.DoubleBounce);
		}
	}

	void JudgeFirstBounce(Vector3 pos){
		bool crossedNet = TennisCourt.SideOf(pos) == ReceiverSide;

		if(isServe){
			bool inBox = TennisCourt.InServiceBox(pos, ReceiverSide, serveToDeuceCourt);
			RulesLog($"serve bounce {pos:F2} inBox={inBox} net={touchedNet} deuce={serveToDeuceCourt} server={(playerHit ? "player" : "cpu")}");

			if(!inBox){
				ShowWrongSide(pos);
				Resolve(BallCall.Fault);
			}
			else if(touchedNet){
				Resolve(BallCall.Let);
			}
			else{
				firstBounceInBounds = true;
			}
			return;
		}

		bool inCourt = crossedNet && TennisCourt.InSinglesCourt(pos, ReceiverSide);
		RulesLog($"rally bounce {pos:F2} in={inCourt} crossed={crossedNet} hitter={(playerHit ? "player" : "cpu")}");

		if(inCourt){
			//leave the point open: the receiver still has to return it before it bounces again
			firstBounceInBounds = true;
		}
		else{
			ShowWrongSide(pos);
			Resolve(crossedNet ? BallCall.Out : BallCall.Net);
		}
	}

	[System.Diagnostics.Conditional("UNITY_EDITOR")]
	static void RulesLog(string msg){
		Debug.Log("[Rules] " + msg);
	}

	//the ball went through one of the out-of-court volumes behind/beside the court
	public void PassedOutOfCourt(){
		if(inactive || pointResolved || !hasBeenHit) return;

		//After a good bounce the ball has got past the receiver: point to the hitter.
		//Before any bounce nothing is decided yet: the ball is judged where it lands.
		if(firstBounceInBounds)
			Resolve(BallCall.DoubleBounce);
	}

	//the ball touched the net (still in play)
	public void TouchedNet(){
		if(!hasBeenHit || pointResolved) return;
		touchedNet = true;
	}

	void Resolve(BallCall call){
		if(pointResolved) return;
		pointResolved = true;

		//who wins the rally, from the hitter's perspective
		bool hitterWins = call == BallCall.DoubleBounce;
		bool playerWins = call == BallCall.FireBall || (playerHit ? hitterWins : !hitterWins);

		if(manager == null) manager = GameObject.FindObjectOfType<GameManager>();
		if(manager != null) manager.OnBallCall(this, call, playerWins);

		if(call == BallCall.Fault || call == BallCall.Let || call == BallCall.Out || call == BallCall.Net){
			inactive = true;
			StartCoroutine(DestroyLater(1.2f));
		}
	}

	IEnumerator DestroyLater(float seconds){
		yield return new WaitForSeconds(seconds);
		if(this != null) Destroy(gameObject);
	}

	void ShowWrongSide(Vector3 pos){
		if(wrongSideEffect != null)
			Instantiate(wrongSideEffect, pos - Vector3.up * offset, wrongSideEffect.transform.rotation);
	}

	//a normal (rally) hit by player/opponent
	public void SetLastHit(bool player){
		this.playerHit = player;
		isServe = false;
		BeginFlight();
	}

	//a serve by player/opponent towards the deuce or advantage court
	public void SetServe(bool player, bool toDeuceCourt){
		this.playerHit = player;
		isServe = true;
		serveToDeuceCourt = toDeuceCourt;
		BeginFlight();
	}

	void BeginFlight(){
		hasBeenHit = true;
		pointResolved = false;
		groundBounceCount = 0;
		firstBounceInBounds = false;
		touchedNet = false;
		lastHitTime = Time.time;
	}

	//retrieve the last hit info (true = the player hit it)
	public bool GetLastHit(){
		return this.playerHit;
	}

	public bool IsServe(){
		return isServe;
	}

	//whether the ball has had a valid in-court ground bounce since the last hit
	public bool FirstBounceInBounds(){
		return firstBounceInBounds;
	}

	//May this side strike the ball now? Not your own shot again, not after the point is over,
	//and a serve must bounce before the receiver may return it.
	public bool CanBeHitBy(bool byPlayer){
		if(inactive || pointResolved || !hasBeenHit) return false;
		if(playerHit == byPlayer) return false;
		if(isServe && groundBounceCount == 0) return false;
		return true;
	}

	//show flames on the ball
	public void Flames(){
		flames.SetActive(true);
		GetComponent<Renderer>().material = flameMat;
		circle.gameObject.SetActive(false);
		anim.SetTrigger("Grow");
	}

	//apply a special-move trail color and start the trajectory modifier
	public void ApplySpecial(ShotType type, Vector3 targetPos){
		if(type == ShotType.Normal) return;

		ShotParams sp = ShotDatabase.Get(type);

		Renderer r = GetComponent<Renderer>();
		if(r != null){
			r.material.color = sp.trailColor;
		}

		if(trajectoryMod != null){
			Vector3 netPivot = new Vector3(0f, transform.position.y, 0f);
			trajectoryMod.Activate(type, targetPos, netPivot);
		}
	}
}
