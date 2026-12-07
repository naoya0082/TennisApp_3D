using NUnit.Framework;
using UnityEngine;

namespace TennisApp.Rules.Tests {

	public class TennisMatchScoreTests {

		static void Win(TennisMatchScore s, Side side, int n){
			for(int i = 0; i < n; i++) s.AwardPoint(side);
		}

		static void WinGames(TennisMatchScore s, Side side, int n){
			for(int i = 0; i < n; i++) Win(s, side, 4);
		}

		[Test]
		public void PointsCountZeroFifteenThirtyForty(){
			TennisMatchScore s = new TennisMatchScore();
			Assert.AreEqual("0", s.PointText(Side.Player));
			Win(s, Side.Player, 1);
			Assert.AreEqual("15", s.PointText(Side.Player));
			Assert.AreEqual("15-LOVE", s.GameCall());
			Win(s, Side.Player, 1);
			Assert.AreEqual("30", s.PointText(Side.Player));
			Win(s, Side.Opponent, 1);
			Assert.AreEqual("30-15", s.GameCall());
			Win(s, Side.Player, 1);
			Assert.AreEqual("40", s.PointText(Side.Player));
			PointOutcome o = s.AwardPoint(Side.Player);
			Assert.IsTrue(o.gameWon);
			Assert.AreEqual(1, s.Games(Side.Player));
			Assert.AreEqual("0", s.PointText(Side.Player));
		}

		[Test]
		public void DeuceAndAdvantage(){
			TennisMatchScore s = new TennisMatchScore();
			Win(s, Side.Player, 3);
			Win(s, Side.Opponent, 3);
			Assert.IsTrue(s.IsDeuce);
			Assert.AreEqual("DEUCE", s.GameCall());

			Assert.IsFalse(s.AwardPoint(Side.Player).gameWon);
			Assert.AreEqual(Side.Player, s.AdvantageTo);
			Assert.AreEqual("AD", s.PointText(Side.Player));
			Assert.AreEqual("40", s.PointText(Side.Opponent));

			Assert.IsFalse(s.AwardPoint(Side.Opponent).gameWon);
			Assert.IsTrue(s.IsDeuce);

			s.AwardPoint(Side.Opponent);
			Assert.IsTrue(s.AwardPoint(Side.Opponent).gameWon);
			Assert.AreEqual(1, s.Games(Side.Opponent));
		}

		[Test]
		public void NoAdDecidingPoint(){
			TennisMatchScore s = new TennisMatchScore(advantage: false);
			Win(s, Side.Player, 3);
			Win(s, Side.Opponent, 3);
			Assert.IsTrue(s.AwardPoint(Side.Opponent).gameWon);
		}

		[Test]
		public void ServeAlternatesEachGameAndCourtAlternatesEachPoint(){
			TennisMatchScore s = new TennisMatchScore(firstServer: Side.Player);
			Assert.AreEqual(Side.Player, s.Server);
			Assert.IsTrue(s.DeuceCourt);
			s.AwardPoint(Side.Player);
			Assert.IsFalse(s.DeuceCourt);
			s.AwardPoint(Side.Opponent);
			Assert.IsTrue(s.DeuceCourt);
			Win(s, Side.Player, 2);
			Assert.AreEqual(Side.Player, s.Server, "40-15: game not over yet");
			Win(s, Side.Player, 1);
			Assert.AreEqual(Side.Opponent, s.Server);
			Assert.IsTrue(s.DeuceCourt);
			WinGames(s, Side.Opponent, 1);
			Assert.AreEqual(Side.Player, s.Server);
		}

		[Test]
		public void SetNeedsTwoGameLead(){
			TennisMatchScore s = new TennisMatchScore(gamesPerSet: 6, tiebreak: true);
			WinGames(s, Side.Player, 5);
			WinGames(s, Side.Opponent, 5);
			PointOutcome o = new PointOutcome();
			for(int i = 0; i < 4; i++) o = s.AwardPoint(Side.Player);
			Assert.IsTrue(o.gameWon);
			Assert.IsFalse(o.setWon, "6-5 is not a set");
			for(int i = 0; i < 4; i++) o = s.AwardPoint(Side.Player);
			Assert.IsTrue(o.setWon, "7-5 wins the set");
			Assert.IsTrue(o.matchWon);
			Assert.AreEqual("7 - 5", s.SetsSummary(false));
		}

		[Test]
		public void TiebreakAtSixAll(){
			TennisMatchScore s = new TennisMatchScore(gamesPerSet: 6, firstServer: Side.Player);
			for(int i = 0; i < 6; i++){
				WinGames(s, Side.Player, 1);
				WinGames(s, Side.Opponent, 1);
			}
			Assert.IsTrue(s.InTiebreak);
			//12 games played, so the first server (player) serves first in the tie-break
			Side first = s.Server;
			Assert.AreEqual(Side.Player, first);
			Assert.IsTrue(s.DeuceCourt);

			//serve order: A, B, B, A, A, B, B ...
			Side[] expected = { first, first.Other(), first.Other(), first, first, first.Other(), first.Other() };
			for(int i = 0; i < expected.Length; i++){
				Assert.AreEqual(expected[i], s.Server, "tiebreak point " + i);
				Assert.AreEqual(i % 2 == 0, s.DeuceCourt, "court on tiebreak point " + i);
				s.AwardPoint(i % 2 == 0 ? Side.Player : Side.Opponent);
			}
			//tiebreak needs 7 points and a 2-point lead
			Assert.AreEqual("4", s.PointText(Side.Player));
			Assert.AreEqual("3", s.PointText(Side.Opponent));
			Win(s, Side.Player, 2);
			Assert.IsTrue(s.InTiebreak);
			PointOutcome o = s.AwardPoint(Side.Player);
			Assert.IsTrue(o.setWon);
			Assert.IsTrue(o.matchWon);
			Assert.AreEqual("7 - 6", s.SetsSummary(false));
		}

		[Test]
		public void AfterTiebreakTheTiebreakReceiverServesNextSet(){
			TennisMatchScore s = new TennisMatchScore(gamesPerSet: 2, setsToWin: 2, firstServer: Side.Player);
			WinGames(s, Side.Player, 1);
			WinGames(s, Side.Opponent, 1);
			WinGames(s, Side.Player, 1);
			WinGames(s, Side.Opponent, 1);
			Assert.IsTrue(s.InTiebreak);
			Side first = s.Server;
			PointOutcome o = new PointOutcome();
			for(int i = 0; i < 7; i++) o = s.AwardPoint(Side.Opponent);
			Assert.IsTrue(o.setWon);
			Assert.IsFalse(o.matchWon);
			Assert.AreEqual(first.Other(), s.Server);
			Assert.AreEqual(1, s.Sets(Side.Opponent));
		}

		[Test]
		public void MatchPointDetection(){
			TennisMatchScore s = new TennisMatchScore(gamesPerSet: 6);
			WinGames(s, Side.Player, 5);
			Assert.IsFalse(s.IsMatchPoint(Side.Player));
			Win(s, Side.Player, 3);
			Assert.IsTrue(s.IsMatchPoint(Side.Player));
			Assert.IsFalse(s.IsMatchPoint(Side.Opponent));
		}

		[Test]
		public void BestOfThree(){
			TennisMatchScore s = new TennisMatchScore(gamesPerSet: 6, setsToWin: 2);
			WinGames(s, Side.Player, 6);
			Assert.IsFalse(s.MatchOver);
			WinGames(s, Side.Opponent, 6);
			Assert.IsFalse(s.MatchOver);
			WinGames(s, Side.Player, 6);
			Assert.IsTrue(s.MatchOver);
			Assert.AreEqual(Side.Player, s.Winner);
			Assert.AreEqual("6 - 0  0 - 6  6 - 0", s.SetsSummary(false));
		}
	}

	public class TennisCourtTests {

		[Test]
		public void SinglesCourtLinesAreIn(){
			//opponent half: z from net (3.67) to baseline (-3.32), x within ±4.90 (+line)
			Assert.IsTrue(TennisCourt.InSinglesCourt(new Vector3(0f, 0f, 0f), Side.Opponent));
			Assert.IsTrue(TennisCourt.InSinglesCourt(new Vector3(4.95f, 0f, -3.35f), Side.Opponent), "on the corner lines");
			Assert.IsFalse(TennisCourt.InSinglesCourt(new Vector3(0f, 0f, -3.6f), Side.Opponent), "long");
			Assert.IsFalse(TennisCourt.InSinglesCourt(new Vector3(5.3f, 0f, 0f), Side.Opponent), "wide (doubles alley)");
			Assert.IsFalse(TennisCourt.InSinglesCourt(new Vector3(0f, 0f, 5f), Side.Opponent), "wrong side of the net");

			Assert.IsTrue(TennisCourt.InSinglesCourt(new Vector3(-2f, 0f, 10.5f), Side.Player));
			Assert.IsFalse(TennisCourt.InSinglesCourt(new Vector3(-2f, 0f, 10.9f), Side.Player));
		}

		[Test]
		public void ServiceBoxesAreDiagonal(){
			//player serves from the deuce court (stands at -x) into the opponent's deuce box (+x)
			Assert.AreEqual(-1f, TennisCourt.ServerSignX(Side.Player, true));
			Assert.IsTrue(TennisCourt.InServiceBox(new Vector3(2f, 0f, 1.5f), Side.Opponent, true));
			Assert.IsFalse(TennisCourt.InServiceBox(new Vector3(-2f, 0f, 1.5f), Side.Opponent, true), "wrong box");
			Assert.IsFalse(TennisCourt.InServiceBox(new Vector3(2f, 0f, -0.5f), Side.Opponent, true), "long");
			Assert.IsTrue(TennisCourt.InServiceBox(new Vector3(0.02f, 0f, 1.5f), Side.Opponent, true), "centre line is in");
			Assert.IsFalse(TennisCourt.InServiceBox(new Vector3(5.1f, 0f, 1.5f), Side.Opponent, true), "wide");

			//opponent serves from their deuce court (+x) into the player's deuce box (-x)
			Assert.AreEqual(1f, TennisCourt.ServerSignX(Side.Opponent, true));
			Assert.IsTrue(TennisCourt.InServiceBox(new Vector3(-2f, 0f, 6f), Side.Player, true));
			Assert.IsTrue(TennisCourt.InServiceBox(new Vector3(2f, 0f, 6f), Side.Player, false));
			Assert.IsFalse(TennisCourt.InServiceBox(new Vector3(-2f, 0f, 7.6f), Side.Player, true), "long");
		}

		[Test]
		public void ServiceBoxPointIsInsideBox(){
			for(int i = 0; i < 4; i++){
				Side r = i < 2 ? Side.Player : Side.Opponent;
				bool deuce = i % 2 == 0;
				Vector3 p = TennisCourt.ServiceBoxPoint(r, deuce, 0.8f, 0.5f);
				Assert.IsTrue(TennisCourt.InServiceBox(p, r, deuce), r + " " + deuce);
			}
		}

		[Test]
		public void BallisticsLandsOnTarget(){
			Vector3 start = new Vector3(-1f, 3f, 9.3f);
			Vector3 target = new Vector3(2f, 0f, 1f);
			float g = 25f;
			Vector3 v = Ballistics.VelocityForLanding(start, target, 18f, g);
			float flat = new Vector2(v.x, v.z).magnitude;
			Assert.AreEqual(18f, flat, 0.01f);
			float t = new Vector2(target.x - start.x, target.z - start.z).magnitude / flat;
			Vector3 land = start + v * t + 0.5f * Vector3.down * g * t * t;
			Assert.AreEqual(target.x, land.x, 0.01f);
			Assert.AreEqual(target.y, land.y, 0.01f);
			Assert.AreEqual(target.z, land.z, 0.01f);
			Assert.Greater(Ballistics.HeightAtNet(start, v, g), TennisCourt.NetHeight);
		}
	}
}
