// if you like my videos , a follow and like would make my day, thanks.

using UnityEngine;
using UnityEngine.Animations.Rigging;

// One script per hand. Put it on the hand's IK object (the one with the Two Bone IK Constraint).
// Three steps, one function each:
//   FindWall()  - sweep a sphere sideways from the shoulder
//   PlaceHand() - put the hand target on the wall
//   BlendIn()   - blend the hand IK in (Timed: by duration and curve, Distance: by how close the wall is)
[RequireComponent(typeof(TwoBoneIKConstraint))]
public class WallHandIK : MonoBehaviour
{
	private enum Side { Right, Left }

	private enum BlendMode
	{
		Timed,      // wall found = blend to 1 over a duration, wall gone = blend to 0
		Distance    // the closer the wall, the higher the weight
	}

	[Header("Which hand")]
	[Tooltip("Which side of the character this hand is on. The wall is searched for on that side.")]
	[SerializeField] private Side side = Side.Right;

	[Header("1. Find the wall")]
	[Tooltip("Layers that count as walls. Put your walls on a Wall layer and pick it here. Leave the character's own layer out.")]
	[SerializeField] private LayerMask wallMask = ~0;
	[Tooltip("Thickness of the sweep, in metres. A thicker sphere does not slip through gaps and small holes.")]
	[SerializeField] private float radius = 0.1f;
	[Tooltip("How far from the shoulder to look for a wall, in metres. Keep it a little shorter than the arm. In Timed mode any wall the sweep hits counts as reachable. In Distance mode the weight is 0 at this distance.")]
	[SerializeField] private float reach = 0.7f;

	[Header("2. Place the hand")]
	[Tooltip("How far the hand rests off the wall surface, in metres. About the thickness of a palm, so the hand does not sink into the wall.")]
	[SerializeField] private float wallOffset = 0.05f;
	[Tooltip("Extra rotation, in degrees, so the palm lies flat on the wall. Hand bones differ per rig: tweak once in Play mode next to a wall.")]
	[SerializeField] private Vector3 rotationOffset;
	[Tooltip("How long the hand takes to slide to a new spot on the wall, in seconds. Lower = snappier, higher = floatier.")]
	[SerializeField] private float followSmoothTime = 0.08f;
	[Tooltip("How fast the palm turns to face the wall. Higher = snappier.")]
	[SerializeField] private float turnSpeed = 15f;

	[Header("3. Blend it in")]
	[Tooltip("Timed: wall found = blend to 1 over a set time, wall gone = blend to 0. Distance: the closer the wall, the higher the weight.")]
	[SerializeField] private BlendMode blendMode = BlendMode.Timed;

	[Header("3a. Timed mode")]
	[Tooltip("Timed mode only. Seconds to blend the hand from the animation onto the wall, once a wall is found.")]
	[SerializeField] private float blendInDuration = 0.3f;
	[Tooltip("Timed mode only. Seconds to blend the hand back to the animation, once the wall is gone.")]
	[SerializeField] private float blendOutDuration = 0.3f;
	[Tooltip("Timed mode only. Shape of the blend. Horizontal = progress (0 to 1), vertical = IK weight (0 to 1). Used for blending in and for blending out.")]
	[SerializeField] private AnimationCurve blendCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

	[Header("3b. Distance mode")]
	[Tooltip("Distance mode only. Distance at which the hand is fully on the wall, in metres. Closer than this = full IK. At the Reach distance the weight is 0.")]
	[SerializeField] private float fullWeightDistance = 0.3f;
	[Tooltip("Distance mode only. How fast the IK weight follows the distance, per second. Higher = snappier.")]
	[SerializeField] private float distanceBlendSpeed = 4f;

	[Header("Debug")]
	[Tooltip("Draws the sweep in the Scene view, and in the Game view with Gizmos on. Yellow = no wall, green = wall found.")]
	[SerializeField] private bool drawGizmos = true;

	private TwoBoneIKConstraint constraint;
	private Transform body;       // the character: its right/left side is the sweep direction
	private Transform shoulder;   // the sweep starts here (the arm's root bone)
	private Transform target;     // the IK Target the hand follows
	private Vector3 targetVelocity;

	private bool hitWall;
	private RaycastHit wallHit;
	private float blendProgress;  // 0 = pure animation, 1 = hand fully on the wall

	private void Awake()
	{
		constraint = GetComponent<TwoBoneIKConstraint>();
		shoulder = constraint.data.root;
		target = constraint.data.target;
		body = GetComponentInParent<Animator>().transform;

		constraint.weight = 0f;   // start with pure animation
	}

	private void Update()
	{
		FindWall();

		if (hitWall) PlaceHand();

		BlendIn();
	}

	// 1) FIND THE WALL: sweep a sphere sideways from the shoulder
	private void FindWall()
	{
		hitWall = Physics.SphereCast(shoulder.position, radius, SideDirection(body), out wallHit,
			reach, wallMask, QueryTriggerInteraction.Ignore);
	}

	// 2) PLACE THE HAND: on the wall, a little off the surface, palm facing it
	private void PlaceHand()
	{
		Vector3 wantedPosition = wallHit.point + wallHit.normal * wallOffset;
		Quaternion wantedRotation = Quaternion.LookRotation(-wallHit.normal, Vector3.up) * Quaternion.Euler(rotationOffset);

		if (blendProgress <= 0f)
		{
			// Hand is fully off the wall: place the target instantly (nobody sees it)
			target.SetPositionAndRotation(wantedPosition, wantedRotation);
			targetVelocity = Vector3.zero;
		}
		else
		{
			// Already touching or blending: slide along the wall smoothly
			target.position = Vector3.SmoothDamp(target.position, wantedPosition, ref targetVelocity, followSmoothTime);
			target.rotation = Quaternion.Slerp(target.rotation, wantedRotation, turnSpeed * Time.deltaTime);
		}
	}

	// 3) BLEND IT IN: pick how the weight is driven
	private void BlendIn()
	{
		if (blendMode == BlendMode.Timed) BlendTimed();
		else BlendByDistance();
	}

	// Timed: wall found = go to 1, wall gone = go to 0, shaped by the curve
	private void BlendTimed()
	{
		float duration = hitWall ? blendInDuration : blendOutDuration;
		float step = Time.deltaTime / Mathf.Max(duration, 0.0001f);

		blendProgress = Mathf.MoveTowards(blendProgress, hitWall ? 1f : 0f, step);

		constraint.weight = Mathf.Clamp01(blendCurve.Evaluate(blendProgress));
	}

	// Distance: the closer the wall, the more the hand reaches it
	private void BlendByDistance()
	{
		float wantedWeight = hitWall ? Mathf.InverseLerp(reach, fullWeightDistance, wallHit.distance) : 0f;

		blendProgress = Mathf.MoveTowards(blendProgress, wantedWeight, distanceBlendSpeed * Time.deltaTime);

		constraint.weight = blendProgress;
	}

	// Which way is "the wall side" for this hand
	private Vector3 SideDirection(Transform from)
	{
		return side == Side.Right ? from.right : -from.right;
	}

	// Optional: draws the sweep in the Scene view (and the Game view with Gizmos on).
	// Delete this method for the on-screen version of the script.
	private void OnDrawGizmos()
	{
		if (!drawGizmos) return;

		var c = GetComponent<TwoBoneIKConstraint>();
		if (c == null || c.data.root == null) return;

		// Same body lookup as Awake, so it works in Edit mode and with any parenting
		Transform b = body;
		if (b == null)
		{
			var animator = GetComponentInParent<Animator>();
			if (animator == null) return;
			b = animator.transform;
		}

		bool showHit = Application.isPlaying && hitWall;

		Vector3 start = c.data.root.position;
		Vector3 end = start + SideDirection(b) * reach;

		Gizmos.color = showHit ? Color.green : Color.yellow;
		Gizmos.DrawWireSphere(start, radius);
		Gizmos.DrawWireSphere(end, radius);
		Gizmos.DrawLine(start, end);

		if (showHit)
		{
			Gizmos.DrawSphere(wallHit.point, 0.04f);
		}
	}
}