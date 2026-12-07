using System.Collections.Generic;
using System.Text;

namespace TennisApp.Rules {

	public struct PointOutcome {
		public Side winner;
		public bool gameWon;
		public bool setWon;
		public bool matchWon;
		public bool tiebreakStarted;
	}

	//Pure tennis scoring: points (0/15/30/40, deuce, advantage), games, sets, tie-break and serve rotation.
	public class TennisMatchScore {

		public readonly int gamesPerSet;     //6 in a standard set
		public readonly int setsToWin;       //1 = one-set match, 2 = best of three
		public readonly bool advantage;      //false = no-ad (deciding point at deuce)
		public readonly bool tiebreak;       //tie-break at gamesPerSet-all
		public readonly int tiebreakPoints;  //7 in a standard tie-break

		readonly int[] points = new int[2];
		readonly int[] games = new int[2];
		readonly int[] sets = new int[2];
		readonly List<int[]> setHistory = new List<int[]>();

		public Side Server { get; private set; }
		public bool InTiebreak { get; private set; }
		public bool MatchOver { get; private set; }
		public Side Winner { get; private set; }

		Side tiebreakFirstServer;

		public TennisMatchScore(int gamesPerSet = 6, int setsToWin = 1, bool advantage = true, bool tiebreak = true,
		                        int tiebreakPoints = 7, Side firstServer = Side.Player){
			this.gamesPerSet = gamesPerSet < 1 ? 1 : gamesPerSet;
			this.setsToWin = setsToWin < 1 ? 1 : setsToWin;
			this.advantage = advantage;
			this.tiebreak = tiebreak;
			this.tiebreakPoints = tiebreakPoints < 1 ? 1 : tiebreakPoints;
			Server = firstServer;
		}

		public int Points(Side s){ return points[(int)s]; }
		public int Games(Side s){ return games[(int)s]; }
		public int Sets(Side s){ return sets[(int)s]; }
		public IList<int[]> CompletedSets { get { return setHistory.AsReadOnly(); } }

		public Side Receiver { get { return Server.Other(); } }

		int PointsPlayedInGame { get { return points[0] + points[1]; } }

		//First point of every game / tie-break is served from the deuce (right) court, then alternate.
		public bool DeuceCourt { get { return PointsPlayedInGame % 2 == 0; } }

		public bool IsDeuce {
			get { return !InTiebreak && advantage && points[0] >= 3 && points[0] == points[1]; }
		}

		//side holding advantage, or null
		public Side? AdvantageTo {
			get {
				if(InTiebreak || !advantage) return null;
				if(points[0] >= 3 && points[1] >= 3 && points[0] != points[1])
					return points[0] > points[1] ? Side.Player : Side.Opponent;
				return null;
			}
		}

		public PointOutcome AwardPoint(Side winner){
			PointOutcome o = new PointOutcome();
			o.winner = winner;
			if(MatchOver) return o;

			int w = (int)winner;
			int l = 1 - w;
			points[w]++;

			bool gameOver;
			if(InTiebreak){
				gameOver = points[w] >= tiebreakPoints && points[w] - points[l] >= 2;
			}
			else if(advantage){
				gameOver = points[w] >= 4 && points[w] - points[l] >= 2;
			}
			else{
				gameOver = points[w] >= 4;
			}

			if(!gameOver){
				if(InTiebreak) Server = TiebreakServer(PointsPlayedInGame);
				return o;
			}

			o.gameWon = true;
			bool wasTiebreak = InTiebreak;
			games[w]++;
			points[0] = points[1] = 0;

			bool setOver;
			if(wasTiebreak){
				setOver = true;
			}
			else{
				setOver = games[w] >= gamesPerSet && games[w] - games[l] >= 2;
			}

			//server for the next game
			if(wasTiebreak){
				//whoever served first in the tie-break receives in the first game of the next set
				Server = tiebreakFirstServer.Other();
				InTiebreak = false;
			}
			else{
				Server = Server.Other();
			}

			if(setOver){
				o.setWon = true;
				setHistory.Add(new int[] { games[0], games[1] });
				sets[w]++;
				games[0] = games[1] = 0;

				if(sets[w] >= setsToWin){
					o.matchWon = true;
					MatchOver = true;
					Winner = winner;
				}
				return o;
			}

			if(tiebreak && games[0] == gamesPerSet && games[1] == gamesPerSet){
				InTiebreak = true;
				tiebreakFirstServer = Server;
				o.tiebreakStarted = true;
			}
			return o;
		}

		//Tie-break: first server serves one point, then players alternate every two points.
		Side TiebreakServer(int pointsPlayed){
			return ((pointsPlayed + 1) / 2) % 2 == 0 ? tiebreakFirstServer : tiebreakFirstServer.Other();
		}

		//"0", "15", "30", "40", "AD" (or tie-break count) for one side
		public string PointText(Side s){
			int me = points[(int)s];
			int them = points[1 - (int)s];
			if(InTiebreak) return me.ToString();
			if(advantage && me >= 3 && them >= 3){
				if(me > them) return "AD";
				return "40";
			}
			switch(me){
				case 0: return "0";
				case 1: return "15";
				case 2: return "30";
				default: return "40";
			}
		}

		//Umpire-style call of the current game score, server's score first.
		public string GameCall(){
			if(InTiebreak){
				int a = points[(int)Server];
				int b = points[(int)Receiver];
				return a == b ? a + " ALL" : a + "-" + b;
			}
			if(IsDeuce) return "DEUCE";
			Side? ad = AdvantageTo;
			if(ad.HasValue) return "ADVANTAGE " + Name(ad.Value);
			if(!advantage && points[0] == 3 && points[1] == 3) return "DECIDING POINT";

			string sv = Word(points[(int)Server]);
			string rc = Word(points[(int)Receiver]);
			if(points[0] == points[1]) return sv + " ALL";
			return sv + "-" + rc;
		}

		static string Word(int p){
			switch(p){
				case 0: return "LOVE";
				case 1: return "15";
				case 2: return "30";
				default: return "40";
			}
		}

		public static string Name(Side s){
			return s == Side.Player ? "YOU" : "CPU";
		}

		//Does `s` win the match if they win the next point?
		public bool IsMatchPoint(Side s){
			if(MatchOver) return false;
			if(sets[(int)s] != setsToWin - 1) return false;
			return IsSetPoint(s);
		}

		public bool IsSetPoint(Side s){
			if(MatchOver || !IsGamePoint(s)) return false;
			int g = games[(int)s] + 1;
			int o = games[1 - (int)s];
			if(InTiebreak) return true;
			return g >= gamesPerSet && g - o >= 2;
		}

		public bool IsGamePoint(Side s){
			int me = points[(int)s] + 1;
			int them = points[1 - (int)s];
			if(InTiebreak) return me >= tiebreakPoints && me - them >= 2;
			if(advantage) return me >= 4 && me - them >= 2;
			return me >= 4;
		}

		public bool IsBreakPoint { get { return !InTiebreak && IsGamePoint(Receiver); } }

		//Score summary from the player's point of view, e.g. "6-4" or "6-4 3-6 7-6".
		public string SetsSummary(bool includeCurrent){
			StringBuilder sb = new StringBuilder();
			foreach(int[] s in setHistory){
				if(sb.Length > 0) sb.Append("  ");
				sb.Append(s[0]).Append(" - ").Append(s[1]);
			}
			if(includeCurrent && !MatchOver){
				if(sb.Length > 0) sb.Append("  ");
				sb.Append(games[0]).Append(" - ").Append(games[1]);
			}
			return sb.ToString();
		}
	}
}
