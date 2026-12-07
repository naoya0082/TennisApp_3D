using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CourtTrigger : MonoBehaviour {

	public GameManager manager;
	public bool net;

	//tell the ball when it touches the net or flies through an out-of-court volume;
	//the ball itself decides (with the tennis rules) whether that ends the point
	void OnTriggerEnter(Collider other){
		if(!other.gameObject.CompareTag("Ball"))
			return;

		Ball ball = other.gameObject.GetComponent<Ball>();
		if(ball == null || ball.inactive)
			return;

		if(net) ball.TouchedNet();
		else    ball.PassedOutOfCourt();
	}
}
