using UnityEngine;

// The supply box for one station's material, like Overcooked's ingredient crates: it never runs out,
// and E pressed at it empty-handed puts a fresh material straight into your hands.
public class InputStation : MonoBehaviour
{
    [Tooltip("The material prefab this box hands out. Its Station lists the same prefab.")]
    [SerializeField] private StationMaterial material;

    public StationMaterial Material => material;

    public Luggage Dispense(Vector3 position, Quaternion rotation)
    {
        if (material == null)
        {
            Debug.LogError($"{nameof(InputStation)} '{name}' has no material to hand out.", this);
            return null;
        }

        StationMaterial made = Instantiate(material, position, rotation);
        made.Source = material;

        // Initialise now rather than in Luggage.Start: Start runs a frame later and would clear the
        // player who is about to grab it.
        Luggage item = made.GetComponent<Luggage>();
        item.Initialize(prefabKey: null);
        return item;
    }
}
