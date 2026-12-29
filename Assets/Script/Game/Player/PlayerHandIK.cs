using UnityEngine;

// Closes the last gap between the hands and the carried item. The pose itself is a clip: the
// controller's Carry state while holding, the wind-up while a throw charges. This only corrects it to
// the size of the item and the bounce of the run. Unity's built-in OnAnimatorIK needs a Humanoid
// avatar and this rig is Generic with no avatar, so the two-bone solve is done here.
//
// Only the clavicle, upper arm, forearm and hand are written. The Rigify twist bones that sit between
// them (DEF-upper_arm.R.001, DEF-forearm.R.001) are children, so they inherit the correction and stay
// valid without being touched.
//
// PlayerGrab says where each wrist belongs (HoldPose). When that is beyond the arm, the target is
// clamped onto the arm's reach, with the elbow still slightly bent. See maxReach.
public class PlayerHandIK : MonoBehaviour
{
    [System.Serializable]
    public class Arm
    {
        [Tooltip("Optional. Swinging the clavicle first buys roughly a third more reach " +
                 "(0.76 to about 1.03 on Annie) before the two-bone solve runs.")]
        public Transform clavicle;
        public Transform upperArm;
        public Transform forearm;
        public Transform hand;

        [Range(0f, 1f)] public float clavicleWeight = 0.6f;
        [Tooltip("Cap on how far the clavicle may swing, so the shoulder doesn't dislocate.")]
        public float clavicleMaxAngle = 28f;

        [Tooltip("Elbow hint, in player-local space. Decides which way the elbow bends.")]
        public Vector3 elbowHint = new(2f, -1f, -1.5f);

        [Tooltip("Hand rotation relative to the luggage.")]
        public Vector3 handEuler;

        [HideInInspector] public Quaternion solvedClavicle;
        [HideInInspector] public Quaternion solvedUpperArm;
        [HideInInspector] public Quaternion solvedForearm;
        [HideInInspector] public Quaternion solvedHand;
    }

    [SerializeField] private PlayerGrab playerGrab;
    [SerializeField] private Arm rightArm = new();
    [SerializeField] private Arm leftArm = new();

    [Header("Running lean")]
    [Tooltip("DEF-spine.001: the chest and everything above it, not the hips.")]
    [SerializeField] private Transform chest;
    [Tooltip("Degrees the chest tips forward while running with an item. The jog leans back, which " +
             "pulls the hands off whatever they are holding.")]
    [SerializeField, Range(0f, 40f)] private float runLean = 18f;

    [Header("Blend")]
    [SerializeField, Range(0f, 1f)] private float maxWeight = 1f;
    [SerializeField, Min(0.01f)] private float blendTime = 0.15f;
    [SerializeField] private bool matchHandRotation = true;

    [Tooltip("How far the hand may extend toward the grip, as a fraction of the arm's " +
             "length. When the grip is out of reach the target is clamped onto this " +
             "sphere, so the arm reaches toward the case with the elbow still bent " +
             "instead of locking straight at a point it can never touch.")]
    [SerializeField, Range(0.5f, 1f)] private float maxReach = 0.95f;

    private PlayerMovement playerMovement;
    private float weight;
    private float leanWeight;
    private bool hasSolvedPose;

    private void Reset() => playerGrab = GetComponent<PlayerGrab>();

    private void Awake()
    {
        if (playerGrab == null) playerGrab = GetComponent<PlayerGrab>();
        playerMovement = GetComponent<PlayerMovement>();
    }

    // LateUpdate, so this runs after the Animator has written the clip's pose.
    private void LateUpdate()
    {
        Luggage held = playerGrab.GetHeldLuggage();
        float step = Time.deltaTime / blendTime;
        weight = Mathf.MoveTowards(weight, held != null ? maxWeight : 0f, step);
        leanWeight = Mathf.MoveTowards(leanWeight, held != null && playerMovement.IsMoving ? 1f : 0f, step);

        // The lean runs first: it moves the shoulders the arms are solved from.
        if (chest != null && leanWeight > 0f)
            chest.Rotate(transform.right, runLean * leanWeight, Space.World);

        if (weight <= 0f)
        {
            hasSolvedPose = false;
        }
        else if (held != null)
        {
            SolveArm(rightArm, playerGrab.GetWristTarget(right: true), held.transform, weight);
            SolveArm(leftArm, playerGrab.GetWristTarget(right: false), held.transform, weight);
            hasSolvedPose = true;
        }
        else if (hasSolvedPose)
        {
            // Just released. Ease the last solved pose back into the animation rather than
            // keep tracking the luggage, which is now flying away from the hand.
            ReleaseArm(rightArm, weight);
            ReleaseArm(leftArm, weight);
        }
    }

    private void SolveArm(Arm arm, Vector3 target, Transform luggage, float blendWeight)
    {
        if (arm.upperArm == null || arm.forearm == null || arm.hand == null) return;

        Quaternion animatedClavicle = arm.clavicle != null ? arm.clavicle.localRotation : Quaternion.identity;
        Quaternion animatedUpperArm = arm.upperArm.localRotation;
        Quaternion animatedForearm = arm.forearm.localRotation;
        Quaternion animatedHand = arm.hand.localRotation;

        // Swing the clavicle partway toward the target first, which buys the arm extra reach.
        SwingClavicle(arm, target);

        // Measured after the clavicle swing, since that is what buys the extra reach.
        // At some points of the run the target is beyond what the arm can span, so pull it back
        // onto the reach sphere: the hand reaches toward the case with the elbow still
        // bent, instead of the solve locking the arm straight at an untouchable point.
        float armLength = Vector3.Distance(arm.upperArm.position, arm.forearm.position)
                        + Vector3.Distance(arm.forearm.position, arm.hand.position);
        Vector3 toTarget = target - arm.upperArm.position;
        float needed = toTarget.magnitude;
        float maxExtension = armLength * maxReach;
        if (needed > maxExtension && needed > 0.0001f)
            target = arm.upperArm.position + toTarget * (maxExtension / needed);

        SolveTwoBone(arm.upperArm, arm.forearm, arm.hand, target, transform.TransformPoint(arm.elbowHint));

        if (matchHandRotation)
            arm.hand.rotation = luggage.rotation * Quaternion.Euler(arm.handEuler);

        if (arm.clavicle != null)
        {
            arm.solvedClavicle = arm.clavicle.localRotation;
            arm.clavicle.localRotation = Quaternion.Slerp(animatedClavicle, arm.solvedClavicle, blendWeight);
        }
        arm.solvedUpperArm = arm.upperArm.localRotation;
        arm.solvedForearm = arm.forearm.localRotation;
        arm.solvedHand = arm.hand.localRotation;

        arm.upperArm.localRotation = Quaternion.Slerp(animatedUpperArm, arm.solvedUpperArm, blendWeight);
        arm.forearm.localRotation = Quaternion.Slerp(animatedForearm, arm.solvedForearm, blendWeight);
        arm.hand.localRotation = Quaternion.Slerp(animatedHand, arm.solvedHand, blendWeight);
    }

    // Rotates the clavicle a fraction of the way toward the target, capped so the shoulder
    // stays anatomically sane. The two-bone solve then finishes the reach.
    private static void SwingClavicle(Arm arm, Vector3 target)
    {
        if (arm.clavicle == null || arm.clavicleWeight <= 0f) return;

        Vector3 claviclePos = arm.clavicle.position;
        Vector3 toHand = arm.hand.position - claviclePos;
        Vector3 toTarget = target - claviclePos;
        if (toHand.sqrMagnitude < 1e-8f || toTarget.sqrMagnitude < 1e-8f) return;

        Quaternion.FromToRotation(toHand, toTarget).ToAngleAxis(out float angle, out Vector3 axis);
        if (float.IsNaN(axis.x) || axis.sqrMagnitude < 1e-8f) return;
        if (angle > 180f) angle -= 360f;

        angle = Mathf.Clamp(angle * arm.clavicleWeight, -arm.clavicleMaxAngle, arm.clavicleMaxAngle);
        arm.clavicle.rotation = Quaternion.AngleAxis(angle, axis) * arm.clavicle.rotation;
    }

    private static void ReleaseArm(Arm arm, float blendWeight)
    {
        if (arm.upperArm == null || arm.forearm == null || arm.hand == null) return;

        if (arm.clavicle != null)
            arm.clavicle.localRotation = Quaternion.Slerp(arm.clavicle.localRotation, arm.solvedClavicle, blendWeight);
        arm.upperArm.localRotation = Quaternion.Slerp(arm.upperArm.localRotation, arm.solvedUpperArm, blendWeight);
        arm.forearm.localRotation = Quaternion.Slerp(arm.forearm.localRotation, arm.solvedForearm, blendWeight);
        arm.hand.localRotation = Quaternion.Slerp(arm.hand.localRotation, arm.solvedHand, blendWeight);
    }

    // Law-of-cosines two-bone solve. The corrections are applied as deltas on top of the
    // pose the Animator just wrote, which is what keeps the in-between twist bones valid.
    private static void SolveTwoBone(Transform upperArm, Transform forearm, Transform hand,
                                     Vector3 target, Vector3 pole)
    {
        Vector3 shoulderPos = upperArm.position;
        Vector3 elbowPos = forearm.position;
        Vector3 handPos = hand.position;

        float upperLength = Vector3.Distance(shoulderPos, elbowPos);
        float forearmLength = Vector3.Distance(elbowPos, handPos);
        if (upperLength <= 0.0001f || forearmLength <= 0.0001f) return;

        // Clamp into the arm's reach, otherwise the elbow locks straight and jitters.
        float reach = Mathf.Clamp(
            Vector3.Distance(shoulderPos, target),
            Mathf.Abs(upperLength - forearmLength) + 0.001f,
            upperLength + forearmLength - 0.001f);

        float shoulderAngleNow = AngleBetween(handPos - shoulderPos, elbowPos - shoulderPos);
        float elbowAngleNow = AngleBetween(shoulderPos - elbowPos, handPos - elbowPos);

        float shoulderAngleWanted = Mathf.Acos(Mathf.Clamp(
            (forearmLength * forearmLength - upperLength * upperLength - reach * reach)
            / (-2f * upperLength * reach), -1f, 1f));
        float elbowAngleWanted = Mathf.Acos(Mathf.Clamp(
            (reach * reach - upperLength * upperLength - forearmLength * forearmLength)
            / (-2f * upperLength * forearmLength), -1f, 1f));

        Vector3 bendAxis = Vector3.Cross(handPos - shoulderPos, pole - shoulderPos);
        if (bendAxis.sqrMagnitude < 1e-8f) bendAxis = Vector3.Cross(handPos - shoulderPos, elbowPos - shoulderPos);
        if (bendAxis.sqrMagnitude < 1e-8f) return;
        bendAxis.Normalize();

        Quaternion upperArmWorld = upperArm.rotation;
        Quaternion forearmWorld = forearm.rotation;

        upperArm.localRotation *= Quaternion.AngleAxis(
            (shoulderAngleWanted - shoulderAngleNow) * Mathf.Rad2Deg,
            Quaternion.Inverse(upperArmWorld) * bendAxis);
        forearm.localRotation *= Quaternion.AngleAxis(
            (elbowAngleWanted - elbowAngleNow) * Mathf.Rad2Deg,
            Quaternion.Inverse(forearmWorld) * bendAxis);

        // Finally swing the whole arm so the hand lands on the target.
        upperArm.rotation = Quaternion.FromToRotation(hand.position - shoulderPos, target - shoulderPos)
                            * upperArm.rotation;
    }

    private static float AngleBetween(Vector3 from, Vector3 to) =>
        Mathf.Acos(Mathf.Clamp(Vector3.Dot(from.normalized, to.normalized), -1f, 1f));
}
