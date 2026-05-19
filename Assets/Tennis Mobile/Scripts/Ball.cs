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
	bool firstBounceInBounds;
	int lastBounceFrame = -1;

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

		if(inactive || pointResolved) return;

		//Multiple ground colliders (court floor + lines + service zones) can fire OnCollisionEnter
		//in the same physics frame for one physical bounce. Count them as one.
		if(Time.frameCount == lastBounceFrame) return;
		lastBounceFrame = Time.frameCount;

		groundBounceCount++;
		Vector3 pos = transform.position;
		//Court bounds derived from the scene's CourtTrigger out-of-bounds volumes:
		//x sidelines past ±~6.4, z back walls past 11.18 (player side) and -7.50 (opp side).
		bool inBounds = pos.x > -4.95f && pos.x < 4.95f && pos.z > -7.50f && pos.z < 11.18f;
		Debug.Log($"[Ball] bounce#{groundBounceCount} pos={pos} inBounds={inBounds} playerHit={playerHit}");

		if(groundBounceCount == 1){
			firstBounceInBounds = inBounds;
			if(!inBounds){
				pointResolved = true;
				Out();
			}
			//in-bounds: leave the point unresolved so the receiver still has a chance to return
		}
		else if(firstBounceInBounds){
			//2nd ground bounce after a valid in-court 1st bounce → receiver failed to return.
			pointResolved = true;
			GameManager mgr = GameObject.FindObjectOfType<GameManager>();
			if(mgr != null) mgr.CourtTriggered(false);
		}
	}
	
	//set the last hit to player/opponent (to remember who hit the ball when the ball is out)
	public void SetLastHit(bool player){
		this.playerHit = player;
		pointResolved = false;
		groundBounceCount = 0;
		firstBounceInBounds = false;
	}

	//retrieve the last hit info
	public bool GetLastHit(){
		return this.playerHit;
	}

	//whether the ball has had a valid in-court ground bounce since the last hit; used by GameManager.CourtTriggered
	public bool FirstBounceInBounds(){
		return firstBounceInBounds;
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
