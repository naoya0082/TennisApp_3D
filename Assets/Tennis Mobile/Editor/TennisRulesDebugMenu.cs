using UnityEditor;

//Editor helpers for checking the tennis rules in play mode.
public static class TennisRulesDebugMenu {
	const string AutoPlayPath = "Tools/Tennis/Auto Play (bot serves and returns)";

	[MenuItem(AutoPlayPath)]
	static void ToggleAutoPlay(){
		Player.DebugAutoPlay = !Player.DebugAutoPlay;
		UnityEditor.Menu.SetChecked(AutoPlayPath, Player.DebugAutoPlay);
	}

	[MenuItem(AutoPlayPath, true)]
	static bool ToggleAutoPlayValidate(){
		UnityEditor.Menu.SetChecked(AutoPlayPath, Player.DebugAutoPlay);
		return true;
	}
}
