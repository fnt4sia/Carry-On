using System;
using System.Collections.Generic;
using UnityEngine;

// Runtime for every carried item — a luggage or a box. Owns the item's type, grabber tracking,
// collision audio and pooling identity.
//
// Items never expire. The pressure comes from the orders' timers, not from every item rotting
// on the floor.
public class Luggage : MonoBehaviour
{
    [Header("Collision Audio")]
    [SerializeField, Min(0f)] private float minimumCollisionAudioSpeed = 1.5f;
    [Tooltip("Minimum impact force before a clip plays. Speed alone counts a glancing scrape " +
             "as a hard hit; this is the force that actually landed. Luggage is 30 kg, so 60 " +
             "is about a 2 m/s head-on hit and a settling nudge is nearer 3.")]
    [SerializeField, Min(0f)] private float minimumCollisionImpulse = 60f;
    [SerializeField, Min(0f)] private float mediumCollisionAudioSpeed = 4f;
    [SerializeField, Min(0f)] private float hardCollisionAudioSpeed = 8f;
    [SerializeField, Min(0f)] private float collisionAudioCooldown = 0.15f;
    [Tooltip("Share of the hit volume for an item no player has picked up yet, so the belt's pile " +
             "stays behind the players' own throws.")]
    [SerializeField, Range(0f, 1f)] private float untouchedHitVolume = 0.3f;

    [SerializeField] private Outline outline;

    [Header("Wrapping")]
    [Tooltip("Plastic shell shown once the item has been wrapped. Authored on the prefab, hidden " +
             "by default; the item itself is never swapped.")]
    [SerializeField] private GameObject wrapVisual;

    [Header("Tag")]
    [Tooltip("VIP tags shown once the item has been tagged, one on its front and one on its back so one " +
             "is always in view. Authored on the prefab, hidden by default.")]
    [SerializeField] private GameObject[] tagVisuals = new GameObject[0];
    [Tooltip("How far each tag moves, in its own directions, when the item is also wrapped, so it hangs " +
             "outside the plastic.")]
    [SerializeField] private Vector3 wrappedTagOffset;

    [Header("Menu")]
    [Tooltip("Menu luggage is scenery: LuggageVisualEffects silences its smoke and throw trail.")]
    public bool isTutorialLuggage;

    [Tooltip("What this item is. An order asks for a type, and any item of that type fills it.")]
    public ItemType type;
    [HideInInspector] public GameObject sourcePrefab;

    private bool isInitialized;
    private Vector3[] tagRestPositions;

    private float nextCollisionAudioTime;

    private List<PlayerGrab> grabbers = new List<PlayerGrab>();
    private PlayerGrab lastGrabber;
    private Rigidbody cachedRigidbody;
    private Collider cachedSurfaceCollider;

    public bool IsDelivered { get; set; }
    // Sitting in a Station's slot: kinematic, and players take it through the station, not by grabbing.
    public bool IsOnStation { get; set; }
    // Set by a Conveyor every physics step it carries this item.
    public float LastConveyorTime { get; set; } = float.NegativeInfinity;
    public bool IsWrapped { get; private set; }
    public bool IsTagged { get; private set; }
    public Rigidbody Body => cachedRigidbody;
    public Collider SurfaceCollider => cachedSurfaceCollider;
    // The bare item's size in its own space. Measured once, before any plastic or tag is shown, so a
    // wrapped item is held exactly like a plain one and still reaches the stations.
    public Bounds LocalBounds { get; private set; }

    // Kept as properties so the three collision-audio thresholds stay ordered even if the
    // inspector values are typed out of order.
    private float MediumCollisionAudioSpeed => Mathf.Max(minimumCollisionAudioSpeed, mediumCollisionAudioSpeed);
    private float HardCollisionAudioSpeed => Mathf.Max(MediumCollisionAudioSpeed, hardCollisionAudioSpeed);

    private void Awake()
    {
        CachePhysicsComponents();
        LocalBounds = MeasureLocalBounds();
        tagRestPositions = Array.ConvertAll(tagVisuals, tag => tag.transform.localPosition);
    }

    private void Start()
    {
        if (!isInitialized)
            Initialize(prefabKey: null);

        if (outline != null) outline.enabled = false;
    }

    /// <summary>
    /// Resets a bag to fresh-from-the-belt state. The spawner calls this on every rent, since a
    /// pooled bag still carries whatever happened to it last time.
    /// </summary>
    public void Initialize(GameObject prefabKey)
    {
        sourcePrefab = prefabKey;
        isInitialized = true;
        IsDelivered = false;
        IsOnStation = false;
        SetWrapped(false);
        SetTagged(false);
        nextCollisionAudioTime = 0f;
        grabbers.Clear();
        lastGrabber = null;
        CachePhysicsComponents();
        UpdateInterpolation();
    }

    private void OnCollisionEnter(Collision collision)
    {
        PlayCollisionAudio(collision);
    }

    private void PlayCollisionAudio(Collision collision)
    {
        // Before the cooldown on purpose: a muted belt hit must not eat the cooldown that a real
        // impact needs.
        if (IsConveyorHit(collision))
            return;

        if (Time.time < nextCollisionAudioTime)
            return;

        float collisionSpeed = collision.relativeVelocity.magnitude;
        if (collisionSpeed < minimumCollisionAudioSpeed)
            return;

        // Speed alone reads a glancing scrape as a hard hit — a bag sliding along a wall or
        // shuffling against another bag keeps its full relative velocity while barely pushing
        // on anything, which is what made the clatter constant. Impulse is the force that
        // actually landed. Like the speed floor, this runs before the cooldown is stamped, so
        // a rejected tap never mutes the real impact a moment later.
        if (collision.impulse.magnitude < minimumCollisionImpulse)
            return;

        nextCollisionAudioTime = Time.time + collisionAudioCooldown;

        int clipIndex = collisionSpeed >= HardCollisionAudioSpeed
            ? 3
            : collisionSpeed >= MediumCollisionAudioSpeed
                ? 2
                : 1;

        string clipName = Sfx.LuggageCollision(IsWindowLikeCollision(collision), clipIndex);
        float volume = Mathf.Lerp(
            0.35f,
            1f,
            Mathf.InverseLerp(minimumCollisionAudioSpeed, HardCollisionAudioSpeed * 1.5f, collisionSpeed));
        if (lastGrabber == null)
            volume *= untouchedHitVolume;
        AudioManager.Instance?.PlaySFX(clipName, volume);
    }

    // A hit against a belt, or against anything while riding one. A bag rattles for its whole trip, so
    // these make no sound and no smoke.
    public bool IsConveyorHit(Collision collision) =>
        Time.time - LastConveyorTime < 0.1f || collision.collider.GetComponentInParent<Conveyor>() != null;

    private static bool IsWindowLikeCollision(Collision collision)
    {
        return ContainsWindowLikeName(collision.collider.name)
            || ContainsWindowLikeName(collision.gameObject.name);
    }

    private static bool ContainsWindowLikeName(string value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && (value.Contains("window", StringComparison.OrdinalIgnoreCase)
                || value.Contains("glass", StringComparison.OrdinalIgnoreCase));
    }

    public void DestroyLuggage()
    {
        DropAllGrabbers();

        if (LuggageSpawner.Instance != null && LuggageSpawner.Instance.ReturnLuggage(this))
            return;

        // Only a bag that came from a pool is expected back in one. Scene-placed luggage has no
        // pool key by design, so destroying it is the normal path, not a fault worth a warning.
        if (sourcePrefab != null)
            Debug.LogWarning($"{nameof(Luggage)} '{name}' could not return to a pool and will be destroyed.", this);

        Destroy(gameObject);
    }

    public void DropAllGrabbers()
    {
        List<PlayerGrab> currentGrabbers = new List<PlayerGrab>(grabbers);
        foreach (var p in currentGrabbers)
        {
            if (p != null) p.Drop();
        }
    }

    public void AddGrabber(PlayerGrab playerGrab)
    {
        if (!grabbers.Contains(playerGrab)) grabbers.Add(playerGrab);
        lastGrabber = playerGrab;
        UpdateInterpolation();
    }

    public PlayerGrab GetLastGrabber()
    {
        return lastGrabber;
    }

    public void RemoveGrabber(PlayerGrab playerGrab)
    {
        if (grabbers.Contains(playerGrab)) grabbers.Remove(playerGrab);
        UpdateInterpolation();
    }

    // Unity smooths a loose item between physics steps. A held one is moved by hand every step, which
    // Unity won't smooth, so its carrier's PlayerSmoothing draws it instead.
    private void UpdateInterpolation()
    {
        if (cachedRigidbody != null)
            cachedRigidbody.interpolation = GetIsGrabbed()
                ? RigidbodyInterpolation.None
                : RigidbodyInterpolation.Interpolate;
    }

    // Wraps (or unwraps) the item in place and shows its plastic shell. The spawner unwraps every
    // item it rents out, through Initialize.
    public void SetWrapped(bool wrapped)
    {
        IsWrapped = wrapped;
        if (wrapVisual != null)
            wrapVisual.SetActive(wrapped);

        for (int i = 0; i < tagVisuals.Length; i++)
        {
            Transform tag = tagVisuals[i].transform;
            tag.localPosition = tagRestPositions[i] + (wrapped ? tag.localRotation * wrappedTagOffset : Vector3.zero);
        }
    }

    // Puts the VIP tags on the item, or takes them off. Same rules as SetWrapped.
    public void SetTagged(bool tagged)
    {
        IsTagged = tagged;
        foreach (GameObject tag in tagVisuals)
            tag.SetActive(tagged);
    }

    public bool GetIsGrabbed()
    {
        return grabbers.Count > 0;
    }

    private void CachePhysicsComponents()
    {
        if (cachedRigidbody == null)
            cachedRigidbody = GetComponent<Rigidbody>();

        if (cachedSurfaceCollider == null)
        {
            Collider[] colliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                if (!colliders[i].isTrigger)
                {
                    cachedSurfaceCollider = colliders[i];
                    break;
                }
            }

            if (cachedSurfaceCollider == null && colliders.Length > 0)
                cachedSurfaceCollider = colliders[0];
        }
    }

    private Bounds MeasureLocalBounds()
    {
        Bounds combined = new Bounds(Vector3.zero, Vector3.one);
        bool initialized = false;

        foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 toItem = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;

            for (int i = 0; i < 8; i++)
            {
                Vector3 side = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                Vector3 corner = toItem.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, side));

                if (!initialized) { combined = new Bounds(corner, Vector3.zero); initialized = true; }
                else combined.Encapsulate(corner);
            }
        }

        return combined;
    }

    public static bool TryGetFromCollider(Collider collider, out Luggage luggage)
    {
        luggage = null;
        if (collider == null)
            return false;

        Rigidbody attachedBody = collider.attachedRigidbody;
        if (attachedBody != null)
            luggage = attachedBody.GetComponentInParent<Luggage>();

        if (luggage == null)
            luggage = collider.GetComponentInParent<Luggage>();

        return luggage != null;
    }
}
