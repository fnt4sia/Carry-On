using UnityEngine;

// Where an item of a given size sits in the hands, in player space: in front while carried, and
// raised in front of the face while a throw charges. An item narrower than the hands sits between
// them; a wider one rests against the palms. Worked out from the size alone, so a new item needs no
// setup.
//
// The numbers fit the carry pose (first frame of throw_Enter) on the rig all four bodies share, so
// they are constants here rather than feel values on the prefabs.
public readonly struct HoldPose
{
    private const float HandGap = 0.67f;        // half the space between the hands
    private const float PalmLength = 0.36f;     // wrist to palm, along the arm

    private const float CarryDistance = 1.1f;   // clears the front knee of the jog
    private const float CarryHeight = 1.85f;
    private const float CarryWristHeight = 1.95f;
    private const float FloorClearance = 0.2f;
    private const float BodyClearance = 0.5f;   // a long narrow item still stays out of the chest

    private const float LiftDistance = 0.6f;    // clears the face, which leans back in the wind-up
    private const float LiftHeight = 2.6f;      // underside of a wide item
    private const float LiftWristHeight = 2.8f;

    private readonly Vector3 carryAnchor, carryWrist, liftAnchor, liftWrist;

    public HoldPose(Vector3 itemSize)
    {
        Vector3 half = itemSize * 0.5f;
        bool wide = half.x > HandGap;
        // High enough for the item to turn upright past its longest diagonal. Any lower and one knocked
        // over, by a machine's edge say, jams a corner on the floor and is carried crooked.
        float carryY = Mathf.Max(CarryHeight, half.magnitude + FloorClearance);

        if (wide)
        {
            carryAnchor = new Vector3(0f, carryY, CarryDistance);
            liftAnchor = new Vector3(0f, LiftHeight + half.y, LiftDistance);
            carryWrist = new Vector3(0.6f, CarryWristHeight, CarryDistance - PalmLength);
            liftWrist = new Vector3(0.6f, LiftWristHeight, LiftDistance - 0.3f);
        }
        else
        {
            float carryZ = Mathf.Max(CarryDistance, BodyClearance + half.z);
            float liftZ = Mathf.Max(0.85f, BodyClearance + half.z);
            carryAnchor = new Vector3(0f, carryY, carryZ - half.z);
            liftAnchor = new Vector3(0f, Mathf.Max(3.1f, LiftHeight + half.y), liftZ - half.z);
            carryWrist = new Vector3(half.x + 0.05f, CarryWristHeight, carryZ - PalmLength);
            liftWrist = new Vector3(half.x + 0.05f, LiftWristHeight, liftZ - PalmLength);
        }
    }

    // The middle of the item's near face. lift: 0 = carried, 1 = raised.
    public Vector3 Anchor(float lift) => Vector3.Lerp(carryAnchor, liftAnchor, lift);

    // Where a wrist goes, measured from the anchor so the hands follow the item itself.
    public Vector3 WristFromAnchor(float lift, bool right)
    {
        Vector3 wrist = Vector3.Lerp(carryWrist, liftWrist, lift) - Anchor(lift);
        if (!right) wrist.x = -wrist.x;
        return wrist;
    }
}
