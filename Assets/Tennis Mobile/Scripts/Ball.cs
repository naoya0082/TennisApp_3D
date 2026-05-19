using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TennisApp.Shots;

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

	bool playerHit;

	BallTrajectoryModifier trajectoryMod;

	int groundBounceCount;
	bool pointResolved;

    void Start(){
		flames.SetActive(false);
		GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj)
        {
			player = playerObj.GetComponent<Player>();
        }

		trajectoryMod = GetComponent<BallTrajectoryModifier>();
		if(trajectoryMod == null){
			trajectoryMod = gameObject.AddComponent<BallTrajectoryModifier>();
		}
    }

    void Update(){
		//pause the circle indicator whenever the ball floats in a fixed position
        if(circle.GetBool("Paused") != rb.isKinematic)
			circle.SetBool("Paused", rb.isKinematic);

		if (transform.position.y < -10)
			Destroy(this.gameObject);
    }
	
	//on collision, check what we hit and show an effect on the ground
	void OnCollisionEnter(Collision other){

		player.upForce = player.defUpForce;

		if (!other.gameObject.CompareTag("Ground"))
			return;

		if(trajectoryMod != null) trajectoryMod.NotifyGroundHit();

		if (flames.activeSelf){
			Instantiate(brokenFloor, transform.position - Vector3.up * offset * 4, brokenFloor.transform.rotation);

			GameObject.FindObjectOfType<GameManager>().FireBall();
			Destroy(gameObject);
		}

		if(inactive) return;

		if(!pointResolved){
			groundBounceCount++;
			if(groundBounceCount >= 2){
				pointResolved = true;
				ResolveDoubleBounce();
				return;
			}
		}

		if  ((playerHit && transform.position.z > 3.75f) ||
			(playerHit && transform.position.z < -3.35f) ||
			(playerHit && transform.position.x < -4.95f) ||
			(playerHit && transform.position.x > 4.95f))
		{
			Out();
			return;
		}

		//Instantiate(ballEffect, transform.position - Vector3.up * offset, ballEffect.transform.rotation);
	}

	//two-bounce rule: whichever side the ball bounced twice on, that side loses the point.
	void ResolveDoubleBounce(){
		GameManager mgr = GameObject.FindObjectOfType<GameManager>();
		if(mgr == null) return;

		bool onOpponentSide = transform.position.z > 0f;
		playerHit = onOpponentSide;
		mgr.CourtTriggered(false);
	}
	
	//set the last hit to player/opponent (to remember who hit the ball when the ball is out)
	public void SetLastHit(bool player){
		this.playerHit = player;
		groundBounceCount = 0;
	}
	
	//retrieve the last hit info
	public bool GetLastHit(){
		return this.playerHit;
	}
	
	//show the effect and destroy ball
	void Out(){
		Instantiate(wrongSideEffect, transform.position - Vector3.up * offset, wrongSideEffect.transform.rotation);
		
		GameObject.FindObjectOfType<GameManager>().Out();
		
		Destroy(gameObject);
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
