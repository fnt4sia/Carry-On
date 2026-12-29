using UnityEngine;

// One use of a Station: the object an InputStation hands out. It needs a Luggage component, so it's
// carried, dropped and thrown like any item, but it never fills an order and no station takes it as
// the item to work on. A station only takes the material its own InputStation gives out.
[RequireComponent(typeof(Luggage))]
public class StationMaterial : MonoBehaviour
{
    // The prefab this came from, set by the InputStation that made it. Stations match on it, so a new
    // material needs no code: make the prefab and drag it into its InputStation and its Station.
    public StationMaterial Source { get; set; }
}
