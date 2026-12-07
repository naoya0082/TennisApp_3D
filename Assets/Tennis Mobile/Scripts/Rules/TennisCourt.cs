using UnityEngine;

namespace TennisApp.Rules {

	//Which end of the court. The player always stays on the near (+z, camera) end and the
	//opponent on the far (-z) end; the game has no change of ends, so this doubles as "who".
	public enum Side { Player = 0, Opponent = 1 }

	public static class SideExt {
		public static Side Other(this Side s){ return s == Side.Player ? Side.Opponent : Side.Player; }
	}

	//Singles court geometry, measured from the painted lines in the Game scene
	//(Stadium/Court line objects). World units, +z towards the camera.
	public static class TennisCourt {
		public const float NetZ = 3.67f;
		public const float NetHeight = 1.12f;

		public const float PlayerBaselineZ = 10.57f;
		public const float OpponentBaselineZ = -3.32f;
		public const float PlayerServiceLineZ = 7.29f;
		public const float OpponentServiceLineZ = 0.0f;

		public const float SinglesHalfWidth = 4.90f;
		public const float CenterX = 0f;

		//The lines are part of the court: a ball touching any part of a line is in.
		//Lines are 0.1 wide; on top of that allow for the ball's contact patch.
		public const float LineHalfWidth = 0.05f;
		public const float ContactTolerance = 0.05f;
		public const float Tolerance = LineHalfWidth + ContactTolerance;

		public static Side SideOf(Vector3 p){
			return p.z > NetZ ? Side.Player : Side.Opponent;
		}

		public static float BaselineZ(Side side){
			return side == Side.Player ? PlayerBaselineZ : OpponentBaselineZ;
		}

		public static float ServiceLineZ(Side side){
			return side == Side.Player ? PlayerServiceLineZ : OpponentServiceLineZ;
		}

		//unit vector (in z) pointing from the net towards this side's baseline
		public static float DepthSign(Side side){
			return side == Side.Player ? 1f : -1f;
		}

		//How far behind the net the point is on the given side (negative = other side).
		public static float DepthFromNet(Vector3 p, Side side){
			return (p.z - NetZ) * DepthSign(side);
		}

		//singles court on one side, lines included
		public static bool InSinglesCourt(Vector3 p, Side side){
			float depth = DepthFromNet(p, side);
			float maxDepth = Mathf.Abs(BaselineZ(side) - NetZ) + Tolerance;
			return depth >= 0f && depth <= maxDepth && Mathf.Abs(p.x - CenterX) <= SinglesHalfWidth + Tolerance;
		}

		//The x sign of the deuce (right-hand) service box on a side, seen by the player standing on that side.
		//The near player faces -z, so their right is -x; the far player faces +z, so their right is +x.
		public static float DeuceSignX(Side side){
			return side == Side.Player ? -1f : 1f;
		}

		//sign of x of the box a serve must land in, on the receiver's side
		public static float BoxSignX(Side receiver, bool deuceCourt){
			float s = DeuceSignX(receiver);
			return deuceCourt ? s : -s;
		}

		//sign of x of the half the server stands behind (the server's own deuce/ad half)
		public static float ServerSignX(Side server, bool deuceCourt){
			float s = DeuceSignX(server);
			return deuceCourt ? s : -s;
		}

		//Service box diagonally opposite the server, lines (service line, centre service line, singles sideline) included.
		public static bool InServiceBox(Vector3 p, Side receiver, bool deuceCourt){
			float depth = DepthFromNet(p, receiver);
			float maxDepth = Mathf.Abs(ServiceLineZ(receiver) - NetZ) + Tolerance;
			if(depth < 0f || depth > maxDepth) return false;

			float lateral = (p.x - CenterX) * BoxSignX(receiver, deuceCourt); //positive inside the correct half
			return lateral >= -Tolerance && lateral <= SinglesHalfWidth + Tolerance;
		}

		//a point inside the service box: depthFrac 0 = net, 1 = service line; widthFrac 0 = centre line, 1 = sideline
		public static Vector3 ServiceBoxPoint(Side receiver, bool deuceCourt, float depthFrac, float widthFrac){
			float depth = Mathf.Abs(ServiceLineZ(receiver) - NetZ) * depthFrac;
			float z = NetZ + depth * DepthSign(receiver);
			float x = CenterX + SinglesHalfWidth * widthFrac * BoxSignX(receiver, deuceCourt);
			return new Vector3(x, 0f, z);
		}
	}

	//Simple drag-free projectile helpers (the ball rigidbody has no drag).
	public static class Ballistics {

		//Velocity that takes a ball from start to land on target (y = target.y) with the given horizontal speed.
		public static Vector3 VelocityForLanding(Vector3 start, Vector3 target, float horizontalSpeed, float gravity){
			Vector3 flat = new Vector3(target.x - start.x, 0f, target.z - start.z);
			float dist = flat.magnitude;
			float t = dist / Mathf.Max(0.01f, horizontalSpeed);
			if(t < 0.05f) t = 0.05f;
			float vy = (target.y - start.y + 0.5f * gravity * t * t) / t;
			Vector3 dir = dist > 0.0001f ? flat / dist : Vector3.forward;
			return dir * (dist / t) + Vector3.up * vy;
		}

		//height of the ball when it passes over the net plane (z = NetZ); +inf if it never gets there
		public static float HeightAtNet(Vector3 start, Vector3 velocity, float gravity){
			if(Mathf.Abs(velocity.z) < 0.0001f) return float.PositiveInfinity;
			float t = (TennisCourt.NetZ - start.z) / velocity.z;
			if(t < 0f) return float.PositiveInfinity;
			return start.y + velocity.y * t - 0.5f * gravity * t * t;
		}
	}
}
