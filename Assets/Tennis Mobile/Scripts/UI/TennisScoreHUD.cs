using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TennisApp.Rules;

namespace TennisApp.UI {
	//Runtime-built scoreboard (sets / games / points, serve marker) and umpire call banner.
	public class TennisScoreHUD : MonoBehaviour {

		CanvasGroup boardGroup;
		Text[] nameTexts = new Text[2];
		Text[] setTexts = new Text[2];
		Text[] gameTexts = new Text[2];
		Text[] pointTexts = new Text[2];
		Text[] serveDots = new Text[2];
		Text serveInfo;

		CanvasGroup callGroup;
		Image callBg;
		Text callText;
		Text callSubText;
		Coroutine callCo;

		static Font LoadBuiltinFont(){
			try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
			catch { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
		}

		public static TennisScoreHUD Create(){
			GameObject go = new GameObject("TennisScoreHUD");
			TennisScoreHUD hud = go.AddComponent<TennisScoreHUD>();
			hud.Build();
			return hud;
		}

		void Build(){
			Canvas canvas = gameObject.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = 8000;

			CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
			scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			scaler.referenceResolution = new Vector2(1080, 1920);
			scaler.matchWidthOrHeight = 0.5f;

			BuildBoard();
			BuildCall();
		}

		RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos){
			GameObject go = new GameObject(name, typeof(RectTransform));
			go.transform.SetParent(parent, false);
			RectTransform rt = go.GetComponent<RectTransform>();
			rt.anchorMin = anchor;
			rt.anchorMax = anchor;
			rt.pivot = pivot;
			rt.sizeDelta = size;
			rt.anchoredPosition = pos;
			return rt;
		}

		Text Label(Transform parent, string name, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color){
			RectTransform rt = Rect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), size, pos);
			Text t = rt.gameObject.AddComponent<Text>();
			t.font = LoadBuiltinFont();
			t.fontSize = fontSize;
			t.fontStyle = FontStyle.Bold;
			t.alignment = align;
			t.color = color;
			t.horizontalOverflow = HorizontalWrapMode.Overflow;
			t.verticalOverflow = VerticalWrapMode.Overflow;
			return t;
		}

		void BuildBoard(){
			//top-left, below the notch / status bar
			RectTransform board = Rect("Scoreboard", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(470, 226), new Vector2(30, -150));
			boardGroup = board.gameObject.AddComponent<CanvasGroup>();
			boardGroup.alpha = 0f;
			Image bg = board.gameObject.AddComponent<Image>();
			bg.color = new Color(0.05f, 0.12f, 0.22f, 0.82f);

			for(int i = 0; i < 2; i++){
				float y = -14 - i * 72;
				serveDots[i] = Label(board, "Serve" + i, new Vector2(10, y), new Vector2(34, 64), 40, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.2f));
				serveDots[i].text = "●";
				nameTexts[i] = Label(board, "Name" + i, new Vector2(46, y), new Vector2(130, 64), 44, TextAnchor.MiddleLeft, Color.white);
				nameTexts[i].text = TennisMatchScore.Name((Side)i);
				setTexts[i] = Label(board, "Sets" + i, new Vector2(180, y), new Vector2(70, 64), 44, TextAnchor.MiddleCenter, new Color(0.7f, 0.8f, 0.9f));
				gameTexts[i] = Label(board, "Games" + i, new Vector2(250, y), new Vector2(80, 64), 48, TextAnchor.MiddleCenter, Color.white);

				RectTransform pbox = Rect("PointBox" + i, board, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120, 62), new Vector2(338, y - 1));
				Image pbg = pbox.gameObject.AddComponent<Image>();
				pbg.color = new Color(1f, 0.86f, 0.2f, 0.95f);
				pointTexts[i] = Label(pbox, "Points" + i, new Vector2(0, 0), new Vector2(120, 62), 44, TextAnchor.MiddleCenter, new Color(0.05f, 0.12f, 0.22f));
			}

			serveInfo = Label(board, "ServeInfo", new Vector2(14, -164), new Vector2(450, 50), 28, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.9f));
			serveInfo.text = "";
		}

		void BuildCall(){
			RectTransform call = Rect("Call", transform, new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f), new Vector2(1080, 230), Vector2.zero);
			callGroup = call.gameObject.AddComponent<CanvasGroup>();
			callGroup.alpha = 0f;
			callGroup.blocksRaycasts = false;
			callBg = call.gameObject.AddComponent<Image>();
			callBg.color = new Color(0f, 0f, 0f, 0.6f);
			callBg.raycastTarget = false;

			RectTransform main = Rect("CallText", call, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1080, 130), new Vector2(0, 28));
			callText = main.gameObject.AddComponent<Text>();
			callText.font = LoadBuiltinFont();
			callText.fontSize = 110;
			callText.fontStyle = FontStyle.Bold;
			callText.alignment = TextAnchor.MiddleCenter;
			callText.horizontalOverflow = HorizontalWrapMode.Overflow;
			callText.raycastTarget = false;

			RectTransform sub = Rect("CallSub", call, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1080, 70), new Vector2(0, -68));
			callSubText = sub.gameObject.AddComponent<Text>();
			callSubText.font = LoadBuiltinFont();
			callSubText.fontSize = 54;
			callSubText.fontStyle = FontStyle.Bold;
			callSubText.alignment = TextAnchor.MiddleCenter;
			callSubText.horizontalOverflow = HorizontalWrapMode.Overflow;
			callSubText.color = Color.white;
			callSubText.raycastTarget = false;
		}

		public void SetBoardVisible(bool visible){
			if(boardGroup != null) boardGroup.alpha = visible ? 1f : 0f;
		}

		public void Refresh(TennisMatchScore score, bool secondServe){
			for(int i = 0; i < 2; i++){
				Side s = (Side)i;
				setTexts[i].text = score.setsToWin > 1 ? score.Sets(s).ToString() : "";
				gameTexts[i].text = score.Games(s).ToString();
				pointTexts[i].text = score.PointText(s);
				serveDots[i].enabled = score.Server == s && !score.MatchOver;
			}

			if(score.MatchOver){
				serveInfo.text = "";
				return;
			}

			string who = score.Server == Side.Player ? "YOUR SERVE" : "CPU SERVE";
			string court = score.DeuceCourt ? "DEUCE COURT" : "AD COURT";
			string label = score.InTiebreak ? "TIE-BREAK · " : "";
			serveInfo.text = label + who + " · " + (secondServe ? "2ND" : "1ST") + " · " + court;
		}

		//show an umpire call, e.g. ("FAULT", null) or ("OUT", "30-15")
		public void Call(string main, string sub, Color color, float hold = 1.1f){
			if(callText == null) return;
			callText.text = main;
			callText.color = color;
			callSubText.text = string.IsNullOrEmpty(sub) ? "" : sub;
			if(callCo != null) StopCoroutine(callCo);
			callCo = StartCoroutine(CallRoutine(hold));
		}

		IEnumerator CallRoutine(float hold){
			float t = 0f;
			const float fade = 0.12f;
			while(t < fade){
				t += Time.unscaledDeltaTime;
				callGroup.alpha = Mathf.Clamp01(t / fade);
				yield return null;
			}
			callGroup.alpha = 1f;
			yield return new WaitForSecondsRealtime(hold);
			t = 0f;
			while(t < 0.3f){
				t += Time.unscaledDeltaTime;
				callGroup.alpha = 1f - Mathf.Clamp01(t / 0.3f);
				yield return null;
			}
			callGroup.alpha = 0f;
			callCo = null;
		}
	}
}
