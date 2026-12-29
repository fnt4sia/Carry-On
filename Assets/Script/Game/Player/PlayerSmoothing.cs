using UnityEngine;

// Draws the player, and the item in their hands, between physics steps. PlayerMovement moves both
// 50 times a second, so on a 60 fps screen every sixth frame showed no movement at all, which reads
// as a stuttering run however good the clip is. Rigidbody.interpolation can't fix it: writing
// transform.position (the player) or calling MovePosition on a loose body (the held item) switches
// it off. Items nobody holds do use it (Luggage).
//
// So each drawn frame shows them part-way between their last two steps, and the real poses are put
// back before the next step. Runs first, so nothing in FixedUpdate ever sees a drawn pose and
// movement, carrying and collisions are unchanged.
[DefaultExecutionOrder(-1000)]
public class PlayerSmoothing : MonoBehaviour
{
    private PlayerGrab playerGrab;
    private readonly SmoothedPose body = new();
    private readonly SmoothedPose heldItem = new();
    private bool stepped;

    private void Awake() => playerGrab = GetComponent<PlayerGrab>();

    private void OnEnable()
    {
        stepped = false;
        body.Follow(transform);
    }

    private void OnDisable()
    {
        body.Restore();
        heldItem.Restore();
        heldItem.Follow(null);
    }

    private void FixedUpdate()
    {
        bool restored = body.Restore();
        restored |= heldItem.Restore();

        // Hand the real poses to physics now. Left for the step itself, they would overwrite the
        // MovePosition that PlayerMovement is about to give the held item.
        if (restored) Physics.SyncTransforms();

        Luggage held = playerGrab != null ? playerGrab.GetHeldLuggage() : null;
        Transform heldTransform = held != null ? held.transform : null;
        if (heldItem.Target != heldTransform) heldItem.Follow(heldTransform);

        body.BeginStep();
        heldItem.BeginStep();
        stepped = true;
    }

    private void Update()
    {
        float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        body.Draw(stepped, t);
        heldItem.Draw(stepped, t);
        stepped = false;
    }

    private class SmoothedPose
    {
        // Further than any step can move (a dash peaks near 0.6 m), so it was a respawn: don't glide.
        private const float TeleportDistance = 1f;

        public Transform Target { get; private set; }

        private Vector3 previousPosition, currentPosition, drawnPosition;
        private Quaternion previousRotation, currentRotation, drawnRotation;
        private bool isDrawn;

        public void Follow(Transform target)
        {
            Target = target;
            isDrawn = false;
            BeginStep();
        }

        // The pose before a step is where the last one ended.
        public void BeginStep()
        {
            if (Target == null) return;
            ReadCurrent();
            previousPosition = currentPosition;
            previousRotation = currentRotation;
        }

        public void Draw(bool stepped, float t)
        {
            if (Target == null) return;

            if (stepped)
            {
                ReadCurrent();
                if ((currentPosition - previousPosition).sqrMagnitude > TeleportDistance * TeleportDistance)
                    BeginStep();
            }
            else if (isDrawn && MovedByOthers())
            {
                // Placed by something else between steps (a spawn point, a station). Start from there.
                BeginStep();
            }

            if (previousPosition == currentPosition && previousRotation == currentRotation)
            {
                Restore();
                return;
            }

            Target.SetPositionAndRotation(
                Vector3.Lerp(previousPosition, currentPosition, t),
                Quaternion.Slerp(previousRotation, currentRotation, t));
            drawnPosition = Target.position;
            drawnRotation = Target.rotation;
            isDrawn = true;
        }

        // Puts the real pose back, unless something else has moved the target since it was drawn.
        public bool Restore()
        {
            bool restore = isDrawn && Target != null && !MovedByOthers();
            if (restore) Target.SetPositionAndRotation(currentPosition, currentRotation);
            isDrawn = false;
            return restore;
        }

        private bool MovedByOthers() =>
            Target.position != drawnPosition || Target.rotation != drawnRotation;

        private void ReadCurrent()
        {
            currentPosition = Target.position;
            currentRotation = Target.rotation;
        }
    }
}
