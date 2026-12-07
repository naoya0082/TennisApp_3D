using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine;
using TennisApp.Rules;
using TennisApp.UI;

//color scheme consisting of a floor, background and court color
[System.Serializable]
public class ColorScheme{
	public Color floor;
	public Color background;
	public Color court;
}

public class GameManager : MonoBehaviour {
    
	public string winScene = "Dance scene";
	public bool playerServeOnly;

	[Header("Tennis rules")]
	//games needed to win a set (6 = standard; the set needs a 2-game lead or a tie-break at 6-6)
	public int gamesPerSet = 6;
	//sets needed to win the match (1 = one-set match, 2 = best of three)
	public int setsToWin = 1;
	//advantage scoring at deuce (off = no-ad / deciding point)
	public bool advantageScoring = true;
	//play a tie-break at games-all
	public bool tiebreakAtGamesAll = true;
	public int tiebreakPoints = 7;
	public Animator transition;
	public Animator cameraZoom;
	public GameObject canvas;
	public VisitorSpawner visitors;
	public CameraMovement cameraMovement;
	
	public GameObject ball;
	
	[HideInInspector]
	public Player player;
	
	[HideInInspector]
	public Opponent opponent;
	
	public Transform spawnPos;
	public Transform opponentSpawnPos;
	public Animator countDown;
	public Transform scoreCamTarget;
	public GameObject[] confetti;
	
	public Text playerPointsLabel;
	public Text opponentPointsLabel;
	
	public Animator playerPointsAnim;
	public Animator opponentPointsAnim;
	
	public Animator matchPoint;
	
	public Color streakColor;
	public Color streakGoneColor;
	public ColorScheme[] colorSchemes;
	public Material floor;
	public Material stadium;
	public Material court;
	
	public AudioSource scorePointAudio;
	public AudioSource losePointAudio;
	public AudioSource matchPointAudio;
	
	public GameObject audioLine;
	public GameObject vibrateLine;
	public Animator pausePanel;
	public GameObject characterAvailableIcon;
	
	[Header("Bonus scene only")]
	public bool bonus;
	public Animator bonuspopup;
	public Text bonuspopupLabel;
	public Text diamondsLabel;
	public Animator diamondLabelAnim;
	
	public int maxBonusTargets;
	
	//haptic feedback setting can be found in the settings menu in game
	bool useHapticFeedback;
	
	TennisMatchScore score;
	TennisScoreHUD scoreHud;
	bool secondServe;
	float playerSpawnOffsetX;
	
	Ball ballScript;
	
	bool resetting;

	[HideInInspector]
	public int bonusDiamonds;

	string activeScene;

	public GameObject adMobInterstitial;
	
	void Awake(){		
		canvas.SetActive(true);
		//PlayerPrefs.DeleteAll();

        activeScene = SceneManager.GetActiveScene().name;
    }
	
	void Start(){

		//initialize colors, player, confetti and audio
		foreach (GameObject conf in confetti){
			conf.SetActive(false);
		}
		
		SetColorScheme();

		score = new TennisMatchScore(gamesPerSet, setsToWin, advantageScoring, tiebreakAtGamesAll, tiebreakPoints, Side.Player);

		if(player != null && spawnPos != null)
			playerSpawnOffsetX = spawnPos.position.x - player.transform.position.x;

		if (activeScene != "Menu"){
			if(!bonus){
				scoreHud = TennisScoreHUD.Create();
				scoreHud.Refresh(score, secondServe);
				PlaceForServe(true);
			}
			player.SetBar(true);
		}

		SetAudio(false);

		if (bonus)
		{
			diamondsLabel.gameObject.SetActive(false);
		}
	}
	
	void SetColorScheme(){
		//assign the colors from a randomly picked color scheme
		int random = Random.Range(0, colorSchemes.Length);
		
		floor.color = colorSchemes[random].floor;
		stadium.color = colorSchemes[random].background;
		court.color = colorSchemes[random].court;
	}
	
	//make the match info object, assign match info and continue to the dance scene
	public IEnumerator Done(bool wonMatch){
		transition.SetTrigger("transition");
		cameraZoom.SetTrigger("zoom");
		
		yield return new WaitForSeconds(1f/4f);
			
		GameObject matchInfo = new GameObject();
		MatchInfo info = matchInfo.AddComponent<MatchInfo>();
		
		info.won = wonMatch;
		info.scoreText = score.SetsSummary(false);
		
		DontDestroyOnLoad(matchInfo);
		
		SceneManager.LoadScene(winScene);
	}
	
	//which service court the next serve goes to (from the server's point of view)
	public bool ServeToDeuceCourt { get { return score == null || score.DeuceCourt; } }

	//create and assign a new ball for the server
	public void Serve(bool byPlayer = true){
		DestroyBall();

		Vector3 pos;
		if(byPlayer || opponent == null){
			pos = spawnPos.position;
			pos.x = player.transform.position.x + playerSpawnOffsetX;
		}
		else{
			pos = opponent.ServeStartPosition();
		}

		GameObject newBall = Instantiate(ball, pos, ball.transform.rotation);

		player.ball = newBall.transform;
		if(opponent != null)
			opponent.ball = newBall.transform;
		
		ballScript = newBall.GetComponent<Ball>();

		if(scoreHud != null)
			scoreHud.SetBoardVisible(true);
	}

	void DestroyBall(){
		if(ballScript != null)
			Destroy(ballScript.gameObject);
		ballScript = null;
	}

	//Called by the ball when its flight is decided (see Ball.Resolve).
	public void OnBallCall(Ball ball, BallCall call, bool playerWins){
		//ignore balls from a previous point
		if(ball != ballScript || resetting)
			return;

		LogCall("call=" + call + " playerWins=" + playerWins + (score != null ? " score(before)=" + score.GameCall() : ""));

		if(bonus){
			if(playerWins) WinPoint(call.ToString().ToUpper());
			else           LosePoint(call.ToString().ToUpper());
			return;
		}

		switch(call){
			case BallCall.Fault:
				StartCoroutine(HandleFault());
				break;
			case BallCall.Let:
				StartCoroutine(HandleLet());
				break;
			case BallCall.FireBall:
				StartCoroutine(cameraMovement.Shake(0.2f, 1.2f));
				WinPoint("FIRE BALL!");
				break;
			case BallCall.Out:
				if(playerWins) WinPoint("OUT"); else LosePoint("OUT");
				break;
			case BallCall.Net:
				if(playerWins) WinPoint("NET"); else LosePoint("NET");
				break;
			default:
				//clean winner / receiver didn't get to it
				bool ace = ball.IsServe();
				string label = ace ? (score.Server == Side.Player ? "ACE!" : "ACE") : (playerWins ? "WINNER!" : "");
				if(playerWins) WinPoint(label); else LosePoint(label);
				break;
		}
	}

	[System.Diagnostics.Conditional("UNITY_EDITOR")]
	static void LogCall(string msg){
		Debug.Log("[Rules] " + msg);
	}

	//kept for compatibility: a fire ball always wins the point
	public void FireBall(){
		if(ballScript != null) OnBallCall(ballScript, BallCall.FireBall, true);
	}
	
	//point to the opponent
	void LosePoint(string call){
		if(!resetting)
			StartCoroutine(CheckAndReset(false, call));
	}
	
	//point to the player
	void WinPoint(string call){
		if (!resetting)
			StartCoroutine(CheckAndReset(true, call));
	}

	//first fault → second serve; second fault → double fault, point to the receiver
	IEnumerator HandleFault(){
		resetting = true;

		if(secondServe){
			resetting = false;
			if(score.Server == Side.Player) LosePoint("DOUBLE FAULT");
			else                            WinPoint("DOUBLE FAULT");
			yield break;
		}

		secondServe = true;
		if(scoreHud != null){
			scoreHud.Call("FAULT", "SECOND SERVE", new Color(1f, 0.55f, 0.2f));
			scoreHud.Refresh(score, secondServe);
		}
		visitors.Disbelief();
		PlaceForServe(false);

		yield return new WaitForSeconds(1.6f);

		resetting = false;
		StartNextServe(false);
	}

	//let: the serve is replayed, the fault count stays the same
	IEnumerator HandleLet(){
		resetting = true;
		if(scoreHud != null)
			scoreHud.Call("LET", secondServe ? "SECOND SERVE" : "FIRST SERVE", new Color(0.5f, 0.85f, 1f));
		PlaceForServe(false);

		yield return new WaitForSeconds(1.6f);

		resetting = false;
		StartNextServe(false);
	}

	//send both players to where they belong for the next serve (server diagonally opposite the receiver's box);
	//snap = put them there right away
	void PlaceForServe(bool snap){
		if(score == null || player == null) return;
		bool deuce = score.DeuceCourt;

		float playerX = score.Server == Side.Player
			? TennisCourt.ServerSignX(Side.Player, deuce) * 1.0f
			: TennisCourt.BoxSignX(Side.Player, deuce) * 2.6f;
		Vector3 pp = player.transform.position;
		pp.x = playerX;
		if(snap) player.PlaceAt(pp);
		else     player.SetTarget(pp);

		if(opponent != null){
			float oppX = score.Server == Side.Opponent
				? TennisCourt.ServerSignX(Side.Opponent, deuce) * 1.0f
				: TennisCourt.BoxSignX(Side.Opponent, deuce) * 2.6f;
			Vector3 op = opponent.transform.position;
			op.x = oppX;
			if(snap) opponent.transform.position = op;
			opponent.SetTarget(op);
		}
	}

	//serve the next ball (first serve after a point, second serve / replay after a fault or let)
	void StartNextServe(bool countdown){
		DestroyBall();
		player.ball = null;
		if(opponent != null) opponent.ball = null;

		PlaceForServe(true);
		if(scoreHud != null) scoreHud.Refresh(score, secondServe);

		if(playerServeOnly || score.Server == Side.Player || opponent == null){
			player.SetBar(true);
		}
		else{
			StartCoroutine(OpponentServe(countdown));
		}
	}
	
	//handles full scoring, zooming, confetti, and reset mechanism
	IEnumerator CheckAndReset(bool wonPoint, string call){
		resetting = true;
		
		if(bonus){
			StartCoroutine(BonusDone());
			
			yield break;
		}

		Side winner = wonPoint ? Side.Player : Side.Opponent;
		PointOutcome outcome = score.AwardPoint(winner);
		secondServe = false;
		
		player.rangeCircle.SetBool("Show", false);
		
		//walk to the positions for the next serve while the score is shown
		PlaceForServe(false);
		
		player.ComboDone(null);
		
		if(ballScript != null && !ballScript.inactive)
			ballScript.inactive = true;

		//umpire: the reason first (OUT / NET / DOUBLE FAULT...), then the score
		string scoreCall = ScoreCall(outcome);
		if(scoreHud != null){
			Color c = wonPoint ? new Color(0.45f, 1f, 0.5f) : new Color(1f, 0.45f, 0.4f);
			if(string.IsNullOrEmpty(call)) scoreHud.Call(scoreCall, null, c, 1.4f);
			else                           scoreHud.Call(call, scoreCall, c, 1.4f);
		}
		
		yield return new WaitForSeconds(0.75f);
		
		cameraMovement.SwitchTargetTemp(scoreCamTarget, 1.5f, 0.5f);
		
		yield return new WaitForSeconds(0.5f);
		
		if(wonPoint){
			visitors.Cheer();
			
			foreach(GameObject conf in confetti){
				conf.SetActive(true);
				
				yield return new WaitForSeconds(0.15f);
			}
			
			playerPointsAnim.SetTrigger("Effect");
			scorePointAudio.Play();
		}
		else{
			visitors.Disbelief();
			opponentPointsAnim.SetTrigger("Effect");
			losePointAudio.Play();
		}
		
		yield return new WaitForSeconds(1f/6f);
		
		UpdateScoreLabels();
		
		GameObject.FindObjectOfType<PowerupBallSpawner>().RandomSpawn();
		
		yield return new WaitForSeconds(0.25f);
		
		if(outcome.matchWon){
			StartCoroutine(Done(outcome.winner == Side.Player));
			yield break;
		}
		
		if(score.IsMatchPoint(Side.Player) || score.IsMatchPoint(Side.Opponent)){
			yield return new WaitForSeconds(0.5f);
			
			matchPoint.SetTrigger("Show");
			matchPointAudio.Play();
			
			yield return new WaitForSeconds(0.5f);
		}
		else if(outcome.gameWon && scoreHud != null){
			yield return new WaitForSeconds(0.4f);
			scoreHud.Call(outcome.tiebreakStarted ? "TIE-BREAK" : "GAMES " + score.Games(Side.Player) + "-" + score.Games(Side.Opponent),
				(score.Server == Side.Player ? "YOUR" : "CPU") + " SERVE", Color.white, 1.0f);
		}
		
		yield return new WaitForSeconds(1f);
		
		foreach(GameObject conf in confetti){
			conf.SetActive(false);
		}
		
		//stale balls are filtered in OnBallCall, so the next serve can be judged straight away
		resetting = false;
		StartNextServe(true);
	}

	//the score part of the umpire call after a point
	string ScoreCall(PointOutcome o){
		if(o.matchWon) return "GAME, SET & MATCH " + TennisMatchScore.Name(o.winner);
		if(o.setWon)   return "GAME & SET " + TennisMatchScore.Name(o.winner);
		if(o.gameWon)  return "GAME " + TennisMatchScore.Name(o.winner);
		return score.GameCall();
	}

	//big stadium score: current points (0/15/30/40/AD or tie-break count)
	void UpdateScoreLabels(){
		opponentPointsLabel.text = score.PointText(Side.Opponent);
		playerPointsLabel.text = score.PointText(Side.Player);

		if(scoreHud != null){
			scoreHud.SetBoardVisible(true);
			scoreHud.Refresh(score, secondServe);
		}
	}
	
	//after the bonus is done, show the popup, wait, and load the game scene
	IEnumerator BonusDone(){
		PlayerPrefs.SetInt("Diamonds", PlayerPrefs.GetInt("Diamonds") + bonusDiamonds);
		bonuspopupLabel.text = "+" + bonusDiamonds;
		
		if(PlayerPrefs.GetInt("Bonus max") < maxBonusTargets - 3)
			PlayerPrefs.SetInt("Bonus max", PlayerPrefs.GetInt("Bonus max") + 1);
		
		bonuspopup.SetTrigger("Play");
		
		yield return new WaitForSeconds(1f);
		
		transition.SetTrigger("transition");
		
		yield return new WaitForSeconds(1f/4f);

		//---ここにインタースティシャル広告を導入---
		if (adMobInterstitial)
        {
			adMobInterstitial.GetComponent<AdMobInterstitial>().ShowAd();
        }
		//------------------------------------
		
		//SceneManager.LoadScene("Player shop");
      
    }
	
	//opponent serves (with a countdown before a first serve)
	IEnumerator OpponentServe(bool countdown){
		if(countdown){
			countDown.SetTrigger("Countdown");
			yield return new WaitForSeconds(3f);
		}
		else{
			yield return new WaitForSeconds(0.8f);
		}
		
		StartCoroutine(opponent.JustHit());
		
		opponent.anim.SetTrigger("Serve");
		
		yield return new WaitForSeconds(0.28f);
		
		Serve(false);
		opponent.ServeBall(score.DeuceCourt, secondServe);
	}
	
	//pause the game by freezing everything
	public void Pause(){
		pausePanel.SetBool("Show", !pausePanel.GetBool("Show"));
		
		StartCoroutine(Freeze(pausePanel.GetBool("Show")));
	}
	
	//freeze everything by changing the timescale
	IEnumerator Freeze(bool freeze){
		if(freeze){
			yield return new WaitForSeconds(1f/3f);
			
			Time.timeScale = 0;
		}
		else{
			Time.timeScale = 1;
		}
	}
	
	//handles the haptic setting (button in the game settings menu)
	//for the haptic implementation, I would recommend the Nice Vibrations asset
	//I couldn't add it to the asset, as it's a paid package
	public void SetHaptic(bool change){
		int haptic = PlayerPrefs.GetInt("Haptic");
		
		if(change){
			haptic = haptic == 0 ? 1 : 0;
			
			PlayerPrefs.SetInt("Haptic", haptic);
		}
		
		vibrateLine.SetActive(haptic == 1);
		
		useHapticFeedback = haptic == 0;
	}
	
	//handles the audio button
	public void SetAudio(bool change){
		int audio = PlayerPrefs.GetInt("Audio");
		
		if(change){
			audio = audio == 0 ? 1 : 0;
			
			PlayerPrefs.SetInt("Audio", audio);
		}
		
		audioLine.SetActive(audio == 1);
		
		AudioListener.volume = audio == 0 ? 1 : 0;
	}
	
	//load the character selection scene
	public void CharacterSelection(){
		SceneManager.LoadScene("Player shop");
	}
	
	//add diamonds to the total bonus collected and update the display label
	public void AddBonus(){
		bonusDiamonds++;
		
		scorePointAudio.Play();
		
		if(!diamondsLabel.gameObject.activeSelf)
			diamondsLabel.gameObject.SetActive(true);
		
		int max = 3 + PlayerPrefs.GetInt("Bonus max");
		
		if(bonusDiamonds >= max){
			resetting = true;
			diamondsLabel.gameObject.SetActive(false);
			
			StartCoroutine(BonusDone());
		}
		else{
			StartCoroutine(UpdateDiamondLabel());
		}
	}
	
	//update the diamonds label
	IEnumerator UpdateDiamondLabel(){
		diamondLabelAnim.SetTrigger("Play");
		
		yield return new WaitForSeconds(1f/6f);
		
		diamondsLabel.text = "" + bonusDiamonds;
	}
	
	public void Home(){
		Time.timeScale = 1;
		SceneManager.LoadScene(0);
		//SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
	}
}
