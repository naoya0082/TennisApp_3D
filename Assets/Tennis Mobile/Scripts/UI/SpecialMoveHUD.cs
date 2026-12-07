using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TennisApp.UI {
    public class SpecialMoveHUD : MonoBehaviour {

        Canvas canvas;
        CanvasGroup bannerGroup;
        Text bannerText;
        CanvasGroup readyGroup;
        Text readyText;

        Coroutine bannerCo;

        static Font LoadBuiltinFont() {
            //Unity renamed the built-in font from "Arial.ttf" (≤2021) to "LegacyRuntime.ttf" (2022+).
            //On 2022+/6 requesting "Arial.ttf" throws, so try the new name first and fall back.
            try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
        }

        void Awake() {
            BuildUI();
            DontDestroyOnLoad(gameObject);
        }

        public static SpecialMoveHUD GetOrCreate() {
            SpecialMoveHUD hud = FindObjectOfType<SpecialMoveHUD>();
            if (hud != null) return hud;
            GameObject go = new GameObject("SpecialMoveHUD");
            return go.AddComponent<SpecialMoveHUD>();
        }

        void BuildUI() {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9000;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            BuildBanner();
            BuildReady();
        }

        void BuildBanner() {
            GameObject bg = new GameObject("Banner", typeof(RectTransform));
            bg.transform.SetParent(transform, false);
            RectTransform brt = bg.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.65f);
            brt.anchorMax = new Vector2(0.5f, 0.65f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(900, 200);
            brt.anchoredPosition = Vector2.zero;

            bannerGroup = bg.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;

            Image bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.65f);

            GameObject txt = new GameObject("Text", typeof(RectTransform));
            txt.transform.SetParent(bg.transform, false);
            RectTransform trt = txt.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            bannerText = txt.AddComponent<Text>();
            bannerText.font = LoadBuiltinFont();
            bannerText.alignment = TextAnchor.MiddleCenter;
            bannerText.fontSize = 96;
            bannerText.fontStyle = FontStyle.Bold;
            bannerText.color = Color.white;
            bannerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            bannerText.verticalOverflow = VerticalWrapMode.Overflow;
            bannerText.text = "";
        }

        void BuildReady() {
            GameObject rg = new GameObject("Ready", typeof(RectTransform));
            rg.transform.SetParent(transform, false);
            RectTransform rrt = rg.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.5f, 0f);
            rrt.anchorMax = new Vector2(0.5f, 0f);
            rrt.pivot = new Vector2(0.5f, 0f);
            rrt.sizeDelta = new Vector2(380, 90);
            rrt.anchoredPosition = new Vector2(0, 250);

            readyGroup = rg.AddComponent<CanvasGroup>();
            readyGroup.alpha = 0f;

            Image rbg = rg.AddComponent<Image>();
            rbg.color = new Color(1f, 0.4f, 0.1f, 0.85f);

            GameObject rtxt = new GameObject("Text", typeof(RectTransform));
            rtxt.transform.SetParent(rg.transform, false);
            RectTransform rtrt = rtxt.GetComponent<RectTransform>();
            rtrt.anchorMin = Vector2.zero;
            rtrt.anchorMax = Vector2.one;
            rtrt.offsetMin = Vector2.zero;
            rtrt.offsetMax = Vector2.zero;

            readyText = rtxt.AddComponent<Text>();
            readyText.font = LoadBuiltinFont();
            readyText.alignment = TextAnchor.MiddleCenter;
            readyText.fontSize = 54;
            readyText.fontStyle = FontStyle.Bold;
            readyText.color = Color.white;
            readyText.text = "SPECIAL READY!";
        }

        public void Show(string moveName, Color tint) {
            if (bannerText == null) return;
            bannerText.text = moveName;
            bannerText.color = tint;
            if (bannerCo != null) StopCoroutine(bannerCo);
            bannerCo = StartCoroutine(BannerRoutine());
        }

        IEnumerator BannerRoutine() {
            float t = 0f;
            const float fadeIn = 0.08f;
            const float hold = 0.6f;
            const float fadeOut = 0.25f;

            while (t < fadeIn) {
                t += Time.unscaledDeltaTime;
                bannerGroup.alpha = Mathf.Clamp01(t / fadeIn);
                yield return null;
            }
            bannerGroup.alpha = 1f;

            yield return new WaitForSecondsRealtime(hold);

            t = 0f;
            while (t < fadeOut) {
                t += Time.unscaledDeltaTime;
                bannerGroup.alpha = 1f - Mathf.Clamp01(t / fadeOut);
                yield return null;
            }
            bannerGroup.alpha = 0f;
            bannerCo = null;
        }

        public void SetReady(bool on) {
            if (readyGroup == null) return;
            readyGroup.alpha = on ? 1f : 0f;
        }
    }
}
