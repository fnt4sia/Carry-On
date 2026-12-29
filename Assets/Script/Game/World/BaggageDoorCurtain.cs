using UnityEngine;

// Keeps the hinged curtain strips simulating.
//
// A strip that is held wide open by a passing bag stops moving, and PhysX puts its
// rigidbody to sleep. A HingeJoint spring cannot wake a sleeping body — only a new
// collision can — so once the bag is gone the strip stays frozen at whatever angle it
// was pinned at, leaving a visible hole in the doorway. The same thing happens on a
// slow swing back: the return dips under the sleep threshold and freezes part-way.
//
// The strips weigh next to nothing (mass 0 in the Inspector, which Unity stores as 0.0000001), so they
// give way to any bag instead of holding it up.
public class BaggageDoorCurtain : MonoBehaviour
{
    private Rigidbody[] strips;

    private void Awake()
    {
        strips = GetComponentsInChildren<Rigidbody>(true);
        foreach (Rigidbody strip in strips)
            strip.sleepThreshold = 0f;
    }

    private void OnEnable()
    {
        // Re-enabling a curtain (or reusing a pooled door) restores the sleeping state
        // the strips had when they were switched off, so wake them again here.
        foreach (Rigidbody strip in strips)
            strip.WakeUp();
    }
}
