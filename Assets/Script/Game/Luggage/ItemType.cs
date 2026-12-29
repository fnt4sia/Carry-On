// What an item is. An order asks for one of these, and any item of that type fills it.
// Set on the prefab (Normal Luggage = Luggage, Box = Box) and never changed at runtime.
public enum ItemType
{
    Luggage,
    Box
}
