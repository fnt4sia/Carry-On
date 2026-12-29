using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Per-player grab / throw / station controller. Reads the Grab and UseStation input, routes Grab
// to a nearby Station or InputStation first, casts for grabbable items, builds a ConfigurableJoint
// to carry one, animates the carry alignment, handles throw-charge timing, and pulls levers on
// UseStation.
public class PlayerGrab : MonoBehaviour
{
    [Header("Detection and Alignment")]
    [SerializeField, Min(0f)] private float grabRadius = 1.4f;
    [SerializeField, Min(0f)] private float grabAlignDuration = 0.6f;

    [Header("Throw")]
    [SerializeField, Min(0f)] private float throwMinHoldTime = 0.25f;
    [SerializeField, Min(0f)] private float throwMaxHoldTime = 1.5f;
    [Tooltip("How far ahead of the player a thrown item first lands, on level floor, at the shortest " +
             "and longest hold. The same for every item, whatever it weighs.")]
    [SerializeField, Min(0f)] private float throwMinDistance = 5f;
    [SerializeField, Min(0f)] private float throwMaxDistance = 50f;
    [Tooltip("Upward speed (m/s) at the shortest and longest hold: how high the throw arcs.")]
    [SerializeField, Min(0f)] private float throwMinRise = 3.3f;
    [SerializeField, Min(0f)] private float throwMaxRise = 13.3f;
    [Tooltip("Seconds the item takes to rise once a throw starts charging. The wind-up clip has the " +
             "hands up at 0.33 s.")]
    [SerializeField, Min(0.01f)] private float liftTime = 0.3f;

    [Header("Bridge Collider")]
    [SerializeField, Min(0f)] private float bridgeWidth = 2f;
    [SerializeField, Min(0f)] private float bridgeHeight = 2f;
    [SerializeField] private float bridgeYOffset = 1f;
    [SerializeField, Min(0f)] private float bridgeExtraZ = 1f;

    // These all configure the carry ConfigurableJoint. The "joint" prefix keeps them from
    // colliding with the local JointDrive / SoftJointLimit builders in CreateGrabJoint.
    [Header("Joint Limits")]
    [SerializeField, Min(0f)] private float jointLinearLimit = 0.05f;
    [SerializeField, Min(0f)] private float jointLinearLimitSpring = 500f;
    [SerializeField, Min(0f)] private float jointLinearLimitDamper = 1000f;

    [Header("Joint Drives")]
    [SerializeField, Min(0f)] private float jointPositionSpring = 3000f;
    [SerializeField, Min(0f)] private float jointPositionDamper = 200f;
    [SerializeField, Min(0f)] private float jointPositionMaximumForce = 5000f;
    [SerializeField, Min(0f)] private float jointAngularSpring = 1000f;
    [SerializeField, Min(0f)] private float jointAngularDamper = 100f;
    [SerializeField, Min(0f)] private float jointAngularMaximumForce = 4000f;

    [Header("Joint Projection and Break")]
    [SerializeField, Min(0f)] private float jointProjectionDistance = 0.05f;
    [SerializeField, Min(0f)] private float jointProjectionAngle = 5f;
    [SerializeField, Min(0f)] private float jointBreakForce = 15000f;
    [SerializeField, Min(0f)] private float jointBreakTorque = 2500f;

    [SerializeField] private Transform grabPoint;
    [SerializeField] private Transform grabAnchor;
    [SerializeField] private LayerMask grabbableLayer;
    [SerializeField] private LayerMask grabBlockLayer;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private Animator animator;

    [Header("Arrow")]
    [SerializeField] private GameObject Arrow;
    [SerializeField] private float ArrowMinScale = 1.5f;
    [SerializeField] private float ArrowMaxScale = 3f;
    [SerializeField] private float ArrowMinZPos = 2f;
    [SerializeField] private float ArrowMaxZPos = 4f;
    [SerializeField] private float ArrowHeight = 2.0f;
    [Tooltip("Width on top of the sprite's own proportions, so a short floor arrow still reads.")]
    [SerializeField, Min(0.1f)] private float ArrowWidthScale = 1f;

    private PlayerInput playerInput;
    private InputAction grabAction;
    private InputAction useStationAction;

    private bool isGrabInputHeld;
    private float grabInputHoldTime;
    private bool throwChargeStarted;

    // The station this player is working with Grab held. While set, the held button drives the
    // station instead of grabbing, dropping or charging a throw.
    private Station workingStation;
    private AudioSource throwBuildUpAudioSource;

    private ConfigurableJoint configurableJoint;
    private Luggage luggageHeld;
    private Rigidbody objectRigidbody;

    private HoldPose holdPose;
    private Vector3 heldPoint;      // where the joint holds the item, in the item's local space
    private Vector3 pointToCentre;  // from there to the item's middle, in metres along the item's axes
    private Quaternion heldTurn;    // how the item is turned in the hands
    private Vector3 heldSize;
    private float lift;             // 0 = carried in front, 1 = raised for the throw

    // How long a picked-up item has to stay straight before it's held by its near side.
    private const float SettleTime = 0.2f;

    // A raised item overlaps the player's capsule, so it only collides with them again once thrown clear.
    private const float ThrowClearTime = 0.3f;

    private GameObject bridgeObject;
    private BoxCollider bridgeBoxCollider;
    private Collider[] heldLuggageColliders;
    private bool bridgePending;
    private readonly Collider[] bridgeHits = new Collider[16];

    private readonly Collider[] nearbyHits = new Collider[32];
    private Outline lastOutlined = null;

    // The throw plays on the Animator's Upper Body layer, whose states leave write defaults off so
    // its empty state lets the walk show through. But a layer like that keeps writing the last pose
    // it played, so after a throw the arms would stay frozen in the follow-through until the next
    // one. The layer is faded out whenever it is back in its empty state.
    private const float UpperBodyFadeTime = 0.15f;
    private int upperBodyLayer = -1;

    private Collider[] playerColliders;
    private Vector3 originalCenterOfMass;
    private bool hasShiftedCoM;

    // Kept as properties so a max typed below its min still yields a usable range rather
    // than a negative one.
    private float ThrowMaxHoldTime => Mathf.Max(throwMinHoldTime, throwMaxHoldTime);
    private float ThrowMaxDistance => Mathf.Max(throwMinDistance, throwMaxDistance);
    private float ThrowMaxRise => Mathf.Max(throwMinRise, throwMaxRise);

    private void OnDisable()
    {
        workingStation = null;
        Drop();
    }

    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();
        grabAction = playerInput.actions.FindAction("Player/Grab", throwIfNotFound: true);
        useStationAction = playerInput.actions.FindAction("Player/UseStation", throwIfNotFound: true);

        playerColliders = GetComponentsInChildren<Collider>();
        bridgeObject = new GameObject("BridgeCollider");
        bridgeObject.transform.SetParent(transform);
        bridgeObject.layer = gameObject.layer;
        bridgeBoxCollider = bridgeObject.AddComponent<BoxCollider>();
        bridgeObject.SetActive(false);
    }

    // Start, not Awake: the Animator lives on the Model child and may not have initialised yet.
    private void Start()
    {
        if (animator != null) upperBodyLayer = animator.GetLayerIndex(AnimId.UpperBodyLayerName);
    }

    void Update()
    {
        if (GameManager.IsWaitingToStart) return;

        bool grabDown = grabAction.WasPressedThisFrame();
        bool grabUp   = grabAction.WasReleasedThisFrame();
        Luggage candidate = luggageHeld == null ? FindBestGrabCandidate() : null;

        // Grab is also the station button, Overcooked-style. Handled before normal grabbing, so putting
        // something on a station never starts a throw charge and working one never grabs.
        if (!ProcessStationInput(grabDown, grabAction.IsPressed()))
            ProcessGrabInput(grabDown, grabUp, candidate);

        // Secondary button: only pulls levers.
        if (useStationAction.WasPressedThisFrame())
            TryUseLever();

        // Arrow charge visual (runs in all scenes). Arrow is optional: a body prefab
        // without one must not break grabbing, so guard instead of dereferencing.
        if (Arrow != null && throwChargeStarted && objectRigidbody != null)
            UpdateArrowChargeVisual();

        if (isGrabInputHeld)
        {
            grabInputHoldTime += Time.deltaTime;

            // Charge feedback (buildup SFX, throw pose, arrow) waits until the press has
            // outlived the drop window, so a quick tap reads as a plain drop with no wind-up.
            if (!throwChargeStarted && luggageHeld != null && grabInputHoldTime >= throwMinHoldTime)
            {
                throwChargeStarted = true;
                StartThrowBuildUpAudio();
                animator.SetBool(AnimId.IsThrowing, true);
                if (Arrow)
                {
                    // Scale before showing, or the arrow renders one frame at whatever
                    // stale scale it was left with (the prefab authors it big).
                    UpdateArrowChargeVisual();
                    Arrow.SetActive(true);
                }
            }
        }

        UpdateOutline(luggageHeld == null ? candidate : null);

        if (luggageHeld != null)
            UpdateBridgeCollider();

        UpdateUpperBodyWeight();
    }

    private void UpdateUpperBodyWeight()
    {
        if (animator == null || upperBodyLayer < 0) return;

        bool idle = !animator.IsInTransition(upperBodyLayer)
                 && animator.GetCurrentAnimatorStateInfo(upperBodyLayer).shortNameHash == AnimId.UpperBodyEmpty;
        float weight = Mathf.MoveTowards(animator.GetLayerWeight(upperBodyLayer), idle ? 0f : 1f,
                                         Time.deltaTime / UpperBodyFadeTime);
        animator.SetLayerWeight(upperBodyLayer, weight);
    }

    private void ProcessGrabInput(bool grabDown, bool grabUp, Luggage candidate)
    {
        if (grabDown && objectRigidbody != null)
        {
            isGrabInputHeld = true;
            grabInputHoldTime = 0f;
        }

        if (grabUp && objectRigidbody != null && isGrabInputHeld)
        {
            if (throwChargeStarted)
            {
                animator.SetBool(AnimId.IsThrowing, false);
                if (Arrow) Arrow.SetActive(false);

                float clampedHoldTime = Mathf.Clamp(grabInputHoldTime, throwMinHoldTime, ThrowMaxHoldTime);
                float holdRange = Mathf.Max(0.01f, ThrowMaxHoldTime - throwMinHoldTime);
                float t = (clampedHoldTime - throwMinHoldTime) / holdRange;
                // Distance grows a little slower than the hold, so short throws stay easy to place.
                Throw(Mathf.Lerp(throwMinDistance, ThrowMaxDistance, Mathf.Pow(t, 1.5f)),
                      Mathf.Lerp(throwMinRise, ThrowMaxRise, t));
            }
            else
            {
                Drop();
            }

            isGrabInputHeld = false;
            throwChargeStarted = false;
        }

        if (grabDown && objectRigidbody == null)
            TryGrab(candidate);
    }

    // Returns true when the Grab button was used by a station this frame.
    //   carrying, at a station     -> put the material in, or put the item on the slot
    //   empty-handed, at a station -> hold to work it if it's stocked, otherwise take the item off
    //   empty-handed, at an input  -> take a fresh material into your hands
    private bool ProcessStationInput(bool grabDown, bool grabHeld)
    {
        if (workingStation != null)
        {
            // Letting go, the use finishing, or walking away all end the session. Progress is kept.
            if (grabHeld && workingStation.CanWork && IsInReach(workingStation))
                workingStation.AddWork(Time.deltaTime);
            else
                workingStation = null;
            return true;
        }

        if (!grabDown)
            return false;

        Station station = FindNearestInReach<Station>();

        if (luggageHeld != null)
        {
            if (station == null)
                return false;

            return luggageHeld.TryGetComponent(out StationMaterial material)
                ? station.TryAddMaterial(material)
                : station.TryPlace(luggageHeld);
        }

        if (station != null && station.HasItem)
        {
            if (station.CanWork)
            {
                workingStation = station;
                station.AddWork(Time.deltaTime);
            }
            else
            {
                TryGrab(station.Take());
            }
            return true;
        }

        InputStation input = FindNearestInReach<InputStation>();
        if (input == null)
            return false;

        TryGrab(input.Dispense(grabPoint.position, grabPoint.rotation));
        return true;
    }

    private T FindNearestInReach<T>() where T : Component
    {
        int hitCount = Physics.OverlapSphereNonAlloc(grabPoint.position, grabRadius, nearbyHits);
        T nearest = null;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = nearbyHits[i];
            nearbyHits[i] = null;
            T found = hit != null ? hit.GetComponentInParent<T>() : null;
            if (found == null) continue;

            float distance = (found.transform.position - grabPoint.position).sqrMagnitude;
            if (distance >= nearestDistance) continue;

            nearest = found;
            nearestDistance = distance;
        }

        return nearest;
    }

    private bool IsInReach(Component target)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(grabPoint.position, grabRadius, nearbyHits);
        bool inReach = false;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = nearbyHits[i];
            nearbyHits[i] = null;
            if (!inReach && hit != null && hit.GetComponentInParent(target.GetType()) == target)
                inReach = true;
        }

        return inReach;
    }

    private void UpdateOutline(Luggage candidate)
    {
        Outline current = candidate != null ? candidate.GetComponent<Outline>() : null;
        if (lastOutlined == current)
            return;

        if (lastOutlined != null)
            lastOutlined.enabled = false;

        lastOutlined = current;
        if (lastOutlined != null)
            lastOutlined.enabled = true;
    }

    private Luggage FindBestGrabCandidate()
    {
        int hitCount = Physics.OverlapSphereNonAlloc(
            grabPoint.position,
            grabRadius,
            nearbyHits,
            grabbableLayer,
            QueryTriggerInteraction.Collide);

        Luggage best = null;
        float bestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = nearbyHits[i];
            nearbyHits[i] = null;
            if (!Luggage.TryGetFromCollider(hit, out Luggage luggage)
                || luggage.Body == null
                || luggage.IsOnStation)
                continue;

            Vector3 toTarget = luggage.Body.worldCenterOfMass - grabPoint.position;
            if (Physics.Raycast(
                    grabPoint.position,
                    toTarget.normalized,
                    toTarget.magnitude,
                    grabBlockLayer,
                    QueryTriggerInteraction.Ignore))
                continue;

            float distance = toTarget.sqrMagnitude;
            if (distance >= bestDistance)
                continue;

            best = luggage;
            bestDistance = distance;
        }

        return best;
    }

    private void TryGrab(Luggage candidateLuggage)
    {
        if (candidateLuggage == null || candidateLuggage.Body == null)
            return;

        objectRigidbody = candidateLuggage.Body;
        luggageHeld = candidateLuggage;

        // Force-drop all other grabbers (steal the luggage).
        luggageHeld.DropAllGrabbers();
        objectRigidbody.isKinematic = false;
        animator.SetBool(AnimId.IsGrabbing, true);
        luggageHeld.AddGrabber(this);
        playerMovement.isGrabbing = true;
        LightLuggageGrab();
        EnableBridgeCollider();
    }

    // Speed is worked out from where the item should land, not from a push: the same push sent a 2 kg
    // tag fifteen times faster than a 30 kg suitcase.
    private void Throw(float distance, float rise)
    {
        if (configurableJoint != null && objectRigidbody != null)
        {
            if (luggageHeld != null)
            {
                DisableBridgeCollider();
                luggageHeld.RemoveGrabber(this);
                luggageHeld = null;
            }

            if (hasShiftedCoM)
            {
                objectRigidbody.centerOfMass = originalCenterOfMass;
                hasShiftedCoM = false;
            }

            Destroy(configurableJoint);
            configurableJoint = null;

            objectRigidbody.linearVelocity = ThrowVelocity(distance, rise);
            StopThrowBuildUpAudio();
            AudioManager.Instance?.PlaySFX(Sfx.PlayerThrow);

            objectRigidbody = null;
            playerMovement.isGrabbing = false;
            animator.SetBool(AnimId.IsGrabbing, false);
        }
    }

    // The velocity that lands the item's underside on the player's floor, `distance` ahead of them.
    private Vector3 ThrowVelocity(float distance, float rise)
    {
        Vector3 centre = objectRigidbody.transform.TransformPoint(heldPoint) + objectRigidbody.transform.rotation * pointToCentre;
        float drop = Mathf.Max(0f, centre.y - heldSize.y * 0.5f - transform.position.y);

        float gravity = -Physics.gravity.y;
        float airTime = (rise + Mathf.Sqrt(rise * rise + 2f * gravity * drop)) / gravity;

        Vector3 forward = transform.forward;
        float alreadyAhead = Vector3.Dot(centre - transform.position, forward);
        float travel = Mathf.Max(0f, distance - alreadyAhead);
        return forward * (travel / Mathf.Max(0.05f, airTime)) + Vector3.up * rise;
    }

    // Raises the held item while a throw charges. PlayerMovement calls it inside its own step, so the
    // item is carried up along with the player's movement instead of being dragged by the joint.
    public void StepLift(float deltaTime)
    {
        lift = Mathf.MoveTowards(lift, throwChargeStarted ? 1f : 0f, deltaTime / liftTime);
        PlaceAnchor();
    }

    private void PlaceAnchor()
    {
        grabAnchor.localPosition = holdPose.Anchor(Mathf.SmoothStep(0f, 1f, lift)) + HoldOffset();
        if (configurableJoint != null)
            configurableJoint.anchor = grabPoint.InverseTransformPoint(grabAnchor.position);
    }

    // From the hold pose's anchor to the held point, in player space. It keeps the item's middle straight
    // ahead and its near side always at the same place: a box picked up sideways starts further out and
    // comes in as it turns, instead of turning through the body. Zero once it's straight.
    private Vector3 HoldOffset()
    {
        Vector3 toPlayer = Quaternion.Inverse(heldTurn) * Vector3.forward;
        float reach = 0.5f * (Mathf.Abs(toPlayer.x) * heldSize.x + Mathf.Abs(toPlayer.y) * heldSize.y + Mathf.Abs(toPlayer.z) * heldSize.z);
        return Vector3.forward * reach - heldTurn * pointToCentre;
    }

    // Where PlayerHandIK should put a wrist. Follows the item itself, so the hands stay on it when it
    // sways or is still on its way up from the floor.
    public Vector3 GetWristTarget(bool right)
    {
        Vector3 nearFace = luggageHeld.transform.TransformPoint(heldPoint) - transform.TransformVector(HoldOffset());
        return nearFace + transform.TransformVector(holdPose.WristFromAnchor(Mathf.SmoothStep(0f, 1f, lift), right));
    }

    private void LightLuggageGrab()
    {
        Bounds localBounds = luggageHeld.LocalBounds;
        heldSize = Vector3.Scale(localBounds.size, luggageHeld.transform.lossyScale);
        holdPose = new HoldPose(heldSize);
        lift = 0f;
        heldTurn = CurrentHeldTurn();

        if (!hasShiftedCoM)
        {
            originalCenterOfMass = objectRigidbody.centerOfMass;
            hasShiftedCoM = true;
        }

        HoldBy(localBounds.center);
        CreateGrabJoint(heldPoint);
        StartCoroutine(StraightenHeldItem(configurableJoint, localBounds));
    }

    private Quaternion CurrentHeldTurn() =>
        Quaternion.Inverse(grabPoint.rotation) * objectRigidbody.transform.rotation;

    private void HoldBy(Vector3 localPoint)
    {
        Vector3 scale = luggageHeld.transform.lossyScale;
        heldPoint = localPoint;
        pointToCentre = Vector3.Scale(luggageHeld.LocalBounds.center - localPoint, scale);
        // Balanced on the joint, so the item hangs level. centerOfMass ignores the transform's scale.
        objectRigidbody.centerOfMass = Vector3.Scale(localPoint, scale);
        if (configurableJoint != null)
            configurableJoint.connectedAnchor = localPoint;
        PlaceAnchor();
    }

    // Turns the item upright and square to the player, back or front first, whichever is nearer to how it
    // lies now, so it never turns more than about a quarter. It's held by its middle for this, which turns
    // easily and stays clear of the body, then by its near side, which gives way at walls instead of being
    // pulled through them. Turns are relative to grabPoint, so it works while the player turns too.
    private IEnumerator StraightenHeldItem(ConfigurableJoint joint, Bounds localBounds)
    {
        Quaternion start = heldTurn;
        Quaternion turnedAround = Quaternion.Euler(0f, 180f, 0f);
        bool backFirst = Quaternion.Angle(start, Quaternion.identity) <= Quaternion.Angle(start, turnedAround);
        Quaternion end = backFirst ? Quaternion.identity : turnedAround;

        float duration = Mathf.Max(0.01f, grabAlignDuration);
        float elapsed = 0f;
        float straightTime = 0f;
        // A heavy item swings past straight and back, so it has to stay there for a moment. Something in
        // the way can keep it from ever getting there, so it isn't waited for forever.
        while (straightTime < SettleTime && elapsed < duration * 3f)
        {
            yield return null;
            if (joint == null) yield break;

            elapsed += Time.deltaTime;
            heldTurn = CurrentHeldTurn();
            straightTime = Quaternion.Angle(heldTurn, end) < 5f ? straightTime + Time.deltaTime : 0f;
            // The joint wants the turn from where it started, not the pose itself.
            joint.targetRotation = Quaternion.Slerp(start, end, Mathf.SmoothStep(0f, 1f, elapsed / duration))
                                 * Quaternion.Inverse(start);
        }

        heldTurn = end;
        Vector3 nearSide = localBounds.center;
        nearSide.z = backFirst ? localBounds.min.z : localBounds.max.z;
        HoldBy(nearSide);
    }

    private void CreateGrabJoint(Vector3 localHoldPoint)
    {
        configurableJoint = grabPoint.gameObject.AddComponent<ConfigurableJoint>();

        Rigidbody grabPointRb = grabPoint.GetComponent<Rigidbody>();
        if (grabPointRb != null) grabPointRb.isKinematic = true;

        JointBreakHandler breakHandler = grabPoint.gameObject.GetComponent<JointBreakHandler>();
        if (breakHandler == null)
        {
            breakHandler = grabPoint.gameObject.AddComponent<JointBreakHandler>();
        }
        breakHandler.playerGrab = this;

        configurableJoint.connectedBody = objectRigidbody;

        configurableJoint.xMotion = ConfigurableJointMotion.Limited;
        configurableJoint.yMotion = ConfigurableJointMotion.Limited;
        configurableJoint.zMotion = ConfigurableJointMotion.Limited;
        SoftJointLimit linearLimit = new SoftJointLimit
        {
            limit = jointLinearLimit
        };
        configurableJoint.linearLimit = linearLimit;

        SoftJointLimitSpring limitSpring = new SoftJointLimitSpring
        {
            spring = jointLinearLimitSpring,
            damper = jointLinearLimitDamper
        };
        configurableJoint.linearLimitSpring = limitSpring;

        configurableJoint.autoConfigureConnectedAnchor = false;
        configurableJoint.connectedAnchor = localHoldPoint;
        // anchor is in the joint's own local space (the joint lives on grabPoint), so
        // convert grabAnchor into that space. Using grabAnchor.localPosition directly
        // would be root-space and get multiplied by grabPoint's scale.
        configurableJoint.anchor = grabPoint.InverseTransformPoint(grabAnchor.position);

        JointDrive fullDrive = new JointDrive
        {
            positionSpring = jointPositionSpring,
            positionDamper = jointPositionDamper,
            maximumForce = jointPositionMaximumForce
        };
        configurableJoint.xDrive = fullDrive;
        configurableJoint.yDrive = fullDrive;
        configurableJoint.zDrive = fullDrive;

        JointDrive angularDrive = new JointDrive
        {
            positionSpring = jointAngularSpring,
            positionDamper = jointAngularDamper,
            maximumForce = jointAngularMaximumForce
        };
        configurableJoint.angularXDrive = angularDrive;
        configurableJoint.angularYZDrive = angularDrive;

        configurableJoint.targetRotation = grabAnchor.localRotation;

        configurableJoint.angularXMotion = ConfigurableJointMotion.Free;
        configurableJoint.angularYMotion = ConfigurableJointMotion.Free;
        configurableJoint.angularZMotion = ConfigurableJointMotion.Free;

        configurableJoint.massScale = 1f;
        configurableJoint.connectedMassScale = 1f;

        configurableJoint.projectionMode = JointProjectionMode.PositionAndRotation;
        configurableJoint.projectionDistance = jointProjectionDistance;
        configurableJoint.projectionAngle = jointProjectionAngle;

        configurableJoint.breakForce = jointBreakForce;
        configurableJoint.breakTorque = jointBreakTorque;
    }

    private void EnableBridgeCollider()
    {
        if (bridgeObject == null || luggageHeld == null) return;

        heldLuggageColliders = luggageHeld.GetComponentsInChildren<Collider>();
        foreach (var col in heldLuggageColliders)
        {
            Physics.IgnoreCollision(bridgeBoxCollider, col, true);
            foreach (var pc in playerColliders)
                Physics.IgnoreCollision(pc, col, true);
        }

        // The bridge is part of the player's body. Grabbing a bag from under others puts its box
        // inside the bags on top, and physics pushing it out of them launched the player, so it
        // only switches on once nothing else is in the way (UpdateBridgeCollider).
        bridgePending = true;
        UpdateBridgeCollider();
    }

    private void DisableBridgeCollider()
    {
        bridgePending = false;
        if (bridgeObject == null) return;

        if (heldLuggageColliders != null)
        {
            if (lift > 0f && isActiveAndEnabled)
                StartCoroutine(CollideOnceClear(luggageHeld, heldLuggageColliders));
            else
                CollideWithPlayer(heldLuggageColliders);
            heldLuggageColliders = null;
        }

        bridgeObject.SetActive(false);
    }

    private IEnumerator CollideOnceClear(Luggage item, Collider[] itemColliders)
    {
        yield return new WaitForSeconds(ThrowClearTime);
        if (item == null || item != luggageHeld) // not if it was caught again meanwhile
            CollideWithPlayer(itemColliders);
    }

    private void CollideWithPlayer(Collider[] itemColliders)
    {
        foreach (var col in itemColliders)
        {
            if (col == null || !col.gameObject.activeInHierarchy) continue;

            Physics.IgnoreCollision(bridgeBoxCollider, col, false);
            foreach (var pc in playerColliders)
                Physics.IgnoreCollision(pc, col, false);
        }
    }

    private void UpdateBridgeCollider()
    {
        if (luggageHeld == null || bridgeBoxCollider == null) return;
        if (lift > 0f) return; // stays where the item was carried, not up in the air
        if (!bridgeObject.activeSelf && !bridgePending) return;

        Vector3 anchorPos = grabAnchor.position;
        Vector3 luggagePos = luggageHeld.transform.position;

        Vector3 dir = luggagePos - anchorPos;
        dir.y = 0;
        float dist = dir.magnitude;

        if (dist < 0.01f) return;

        float totalLength = dist + bridgeExtraZ;
        // Shift midpoint back toward player by half of bridgeExtraZ so the collider extends behind the anchor
        Vector3 dirNorm = dir.normalized;
        Vector3 midpoint = anchorPos + dirNorm * (dist * 0.5f - bridgeExtraZ * 0.5f);
        midpoint.y = anchorPos.y + bridgeYOffset;

        bridgeObject.transform.position = midpoint;
        bridgeObject.transform.rotation = Quaternion.LookRotation(dirNorm);
        bridgeBoxCollider.size = new Vector3(bridgeWidth, bridgeHeight, totalLength);
        bridgeBoxCollider.center = Vector3.zero;

        if (bridgePending && !IsBridgeBlocked())
        {
            bridgePending = false;
            bridgeObject.SetActive(true);
        }
    }

    // True while anything other than this player and its own bag sits inside the bridge's box.
    private bool IsBridgeBlocked()
    {
        Transform box = bridgeObject.transform;
        int hitCount = Physics.OverlapBoxNonAlloc(
            box.position, bridgeBoxCollider.size * 0.5f, bridgeHits, box.rotation, ~0,
            QueryTriggerInteraction.Ignore);

        bool blocked = false;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = bridgeHits[i];
            bridgeHits[i] = null;
            if (blocked || hit == null || hit == bridgeBoxCollider) continue;
            if (System.Array.IndexOf(playerColliders, hit) >= 0) continue;
            if (System.Array.IndexOf(heldLuggageColliders, hit) >= 0) continue;
            blocked = true;
        }

        return blocked;
    }

    // Grows the arrow and pushes it out over the same min→max hold window the throw force
    // uses, so it appears at ArrowMinScale the moment the charge starts and peaks with it.
    private void UpdateArrowChargeVisual()
    {
        float holdRange = Mathf.Max(0.01f, ThrowMaxHoldTime - throwMinHoldTime);
        float t = Mathf.Clamp01((grabInputHoldTime - throwMinHoldTime) / holdRange);

        // The arrow lies flat with its length on local X and its width on local Y.
        float arrowScale = Mathf.Lerp(ArrowMinScale, ArrowMaxScale, t);
        Arrow.transform.localScale = new Vector3(arrowScale, arrowScale * ArrowWidthScale, arrowScale);

        float arrowZPos = Mathf.Lerp(ArrowMinZPos, ArrowMaxZPos, t);
        Arrow.transform.localPosition = new Vector3(0, ArrowHeight, arrowZPos);
    }

    private bool TryUseLever()
    {
        int hitCount = Physics.OverlapSphereNonAlloc(grabPoint.position, grabRadius, nearbyHits);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = nearbyHits[i];
            nearbyHits[i] = null;
            Lever lever = hit.GetComponentInParent<Lever>();
            if (lever == null) continue;

            lever.Use();
            return true;
        }

        return false;
    }

    public void Drop()
    {
        if (Arrow) Arrow.SetActive(false);
        StopThrowBuildUpAudio();

        grabInputHoldTime = 0f;
        isGrabInputHeld = false;
        throwChargeStarted = false;

        if (objectRigidbody != null && hasShiftedCoM)
        {
            objectRigidbody.centerOfMass = originalCenterOfMass;
            hasShiftedCoM = false;
        }

        DisableBridgeCollider();

        if (luggageHeld != null)
        {
            luggageHeld.RemoveGrabber(this);
            luggageHeld = null;
        }

        if (configurableJoint != null)
            Destroy(configurableJoint);

        configurableJoint = null;
        objectRigidbody = null;
        if (playerMovement != null)
            playerMovement.isGrabbing = false;
        if (animator != null)
        {
            animator.SetBool(AnimId.IsGrabbing, false);
            animator.SetBool(AnimId.IsThrowing, false);
        }
    }

    public int GetPlayerIndex()
    {
        return playerInput != null ? playerInput.playerIndex : -1;
    }

    public Luggage GetHeldLuggage()
    {
        return luggageHeld;
    }

    public Vector3 GetGrabAnchorWorldPosition()
    {
        return grabAnchor.position;
    }

    // Played once, not looped: the clip rises for as long as a full charge takes and then ends, so
    // looping it sounded like the charge starting over.
    private void StartThrowBuildUpAudio()
    {
        StopThrowBuildUpAudio();
        throwBuildUpAudioSource = AudioManager.Instance?.PlayDedicatedSFX(Sfx.PlayerThrowBuildup);
    }

    private void StopThrowBuildUpAudio()
    {
        AudioManager.Instance?.StopSFX(throwBuildUpAudioSource);
        throwBuildUpAudioSource = null;
    }

    private void OnDrawGizmosSelected()
    {
        if (grabPoint == null) return;

        // Draw grab detection sphere
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(grabPoint.position, grabRadius);

        // Draw block raycast to nearest luggage in range
        Collider[] nearby = Physics.OverlapSphere(grabPoint.position, grabRadius, grabbableLayer);
        foreach (var hit in nearby)
        {
            Rigidbody rb = hit.attachedRigidbody;
            if (rb == null) continue;

            Vector3 toTarget = rb.worldCenterOfMass - grabPoint.position;

            if (Physics.Raycast(grabPoint.position, toTarget.normalized, out RaycastHit blockHit, toTarget.magnitude, grabBlockLayer))
            {
                // Blocked - red line to wall, then dashed to luggage
                Gizmos.color = Color.red;
                Gizmos.DrawLine(grabPoint.position, blockHit.point);
                Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
                Gizmos.DrawLine(blockHit.point, rb.worldCenterOfMass);
            }
            else
            {
                // Clear - green line to luggage
                Gizmos.color = Color.green;
                Gizmos.DrawLine(grabPoint.position, rb.worldCenterOfMass);
            }
        }
    }

}
