using System;
using System.Collections;
using UnityEngine;

// A machine that does something to an item, Overcooked-style. Every use costs one material, which
// players fetch from this station's InputStation. All on the Grab button (E):
//
//   E carrying an item       -> puts it on the slot (allowed with or without material)
//   E carrying its material  -> stocks the station for one use
//   hold E, empty-handed     -> works a stocked station; progress fills over workTime and is kept
//                               if you let go
//   done                     -> Process() runs and the material is used up; E takes the item off
//
// An unstocked station can't be worked, so E there just takes the item back off.
//
// This base class does nothing to the item. A real station subclasses it and overrides Process,
// and CanAccept if it only takes some items.
public class Station : MonoBehaviour
{
    [Tooltip("The material prefab this station uses: the same prefab its InputStation hands out.")]
    [SerializeField] private StationMaterial requiredMaterial;
    [Tooltip("Where a placed item sits. The item takes this transform's rotation too.")]
    [SerializeField] private Transform itemSlot;
    [Tooltip("Seconds of held E to finish one use.")]
    [SerializeField, Min(0.1f)] private float workTime = 2f;
    [Tooltip("Plays the working animation: a controller with one state, whose clip is one whole use. The " +
             "clip follows the progress, whatever its length, so it stops when E is let go and carries " +
             "on from there. Optional.")]
    [SerializeField] private Animator workAnimator;

    private const float TakeOffTime = 0.6f;

    private Luggage item;
    private float progress;

    public Luggage Item => item;
    public bool HasItem => item != null;
    public bool IsStocked { get; private set; }
    public bool IsDone { get; private set; }
    public bool CanWork => item != null && IsStocked && !IsDone;
    public float Progress01 => Mathf.Clamp01(progress / workTime);
    public StationMaterial RequiredMaterial => requiredMaterial;

    // Raised when an item goes on or comes off, the station is stocked, or a use finishes.
    public event Action Changed;

    private void Awake()
    {
        // The clip never runs by itself: ShowProgress puts it where the progress is.
        if (workAnimator != null)
            workAnimator.speed = 0f;
    }

    // The clip may move the slot (the wrapping machine's turns with its turntable), so the item goes
    // along. After the Animator, which writes the slot between Update and LateUpdate.
    private void LateUpdate()
    {
        if (item != null && itemSlot != null)
            item.transform.SetPositionAndRotation(itemSlot.position, itemSlot.rotation);
    }

    private void ShowProgress()
    {
        // State 0 is whichever state is current, so the controller's state can have any name.
        if (workAnimator != null)
            workAnimator.Play(0, 0, Progress01);
    }

    // Which items this station works on. Materials are never the item being worked.
    public virtual bool CanAccept(Luggage candidate) => !candidate.TryGetComponent(out StationMaterial _);

    public bool TryAddMaterial(StationMaterial material)
    {
        if (IsStocked || material == null || requiredMaterial == null || material.Source != requiredMaterial)
            return false;

        IsStocked = true;
        // Drops it out of the player's hands and removes it.
        material.GetComponent<Luggage>().DestroyLuggage();
        Changed?.Invoke();
        return true;
    }

    public bool TryPlace(Luggage candidate)
    {
        if (item != null || candidate == null || !CanAccept(candidate))
            return false;

        candidate.DropAllGrabbers();

        Rigidbody body = candidate.Body;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;

        Transform slot = itemSlot != null ? itemSlot : transform;
        body.position = slot.position;
        body.rotation = slot.rotation;
        candidate.transform.SetPositionAndRotation(slot.position, slot.rotation);
        candidate.IsOnStation = true;

        item = candidate;
        progress = 0f;
        IsDone = false;
        ShowProgress();
        Changed?.Invoke();
        return true;
    }

    public void AddWork(float deltaTime)
    {
        if (!CanWork)
            return;

        progress += deltaTime;
        ShowProgress();
        if (progress < workTime)
            return;

        IsDone = true;
        IsStocked = false; // one use per material
        Process(item);
        Changed?.Invoke();
    }

    // Hands the item back to physics and empties the slot. The caller puts it in a player's hands.
    public Luggage Take()
    {
        if (item == null)
            return null;

        Luggage taken = item;
        item = null;
        progress = 0f;
        IsDone = false;
        ShowProgress();

        taken.IsOnStation = false;
        taken.Body.isKinematic = false;
        StartCoroutine(LetThrough(taken));
        Changed?.Invoke();
        return taken;
    }

    // An item comes off lower than it sat, so it used to catch on the machine's edge and tip over. It
    // passes through its own machine until it's in the player's hands.
    private IEnumerator LetThrough(Luggage taken)
    {
        Collider itemCollider = taken.SurfaceCollider;
        Collider[] own = GetComponentsInChildren<Collider>();
        foreach (Collider part in own)
            Physics.IgnoreCollision(itemCollider, part, true);

        yield return new WaitForSeconds(TakeOffTime);

        if (itemCollider == null || !itemCollider.gameObject.activeInHierarchy) yield break;
        foreach (Collider part in own)
            Physics.IgnoreCollision(itemCollider, part, false);
    }

    // What this station does to the item once a use finishes. Each real station overrides it.
    protected virtual void Process(Luggage processed)
    {
    }
}
