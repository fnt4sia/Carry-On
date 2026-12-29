using System.Collections.Generic;
using UnityEngine;

// ScriptableObject defining a level's tuning: round timer, 1/2/3-star score thresholds,
// item spawner settings (pool, spawn interval, active cap), orders, and points per order.
[CreateAssetMenu(fileName = "LevelConfig", menuName = "Carry On/Level Config")]
public class LevelConfig : ScriptableObject
{
    [Header("Identity & Progression")]
    [Tooltip("Stable save-data key. Do not change after shipping a level.")]
    public string levelId = "stage-1";
    [Tooltip("Scene name as listed in Build Settings.")]
    public string sceneName = "Stage_1";
    public string displayName = "Stage 1";
    [TextArea] public string description;
    public bool unlockedByDefault;
    public LevelConfig nextLevel;

    [Header("Stage Select Ticket")]
    [Tooltip("Flight number printed on the ticket stub, e.g. AB01.")]
    public string flightCode = "AB01";
    [Tooltip("Departure airport code, e.g. CGK.")]
    public string originCode = "CGK";
    [Tooltip("Departure city printed under the code, e.g. JAKARTA.")]
    public string originName = "JAKARTA";
    [Tooltip("Arrival airport code, e.g. DPS.")]
    public string destinationCode = "DPS";
    [Tooltip("Arrival city printed under the code, e.g. BALI.")]
    public string destinationName = "BALI";
    [Tooltip("Screenshot shown in the ticket's preview window. Optional.")]
    public Sprite previewImage;

    [Header("Timer")]
    public float gameTime = 120f;

    [Header("Star Thresholds (score needed for 1★ / 2★ / 3★)")]
    public int star1Score = 30;
    public int star2Score = 60;
    public int star3Score = 90;

    [Header("Spawner — Item Pool")]
    [Tooltip("Items the belt drops (luggage, box). Each prefab sets its own type.")]
    public List<GameObject> luggagePrefabs;

    [Header("Spawner — Pacing")]
    [Tooltip("Seconds between spawns. The belt runs flat; there are no waves.")]
    public float spawnInterval = 1f;
    [Tooltip("Bags one spawner will keep in play at once. Bags never expire, so this is the only " +
             "thing stopping an ignored belt from burying the arena.")]
    public int maxActiveLuggage = 14;

    [Header("Scoring")]
    [Tooltip("Points for each order filled at the gate.")]
    public int scoreCorrectDelivery = 10;

    [Header("Orders")]
    [Tooltip("Items an order may ask for, one item per order. Each must come out of luggagePrefabs, " +
             "or an order for it can never be filled.")]
    public List<ItemType> orderItems = new() { ItemType.Luggage, ItemType.Box };
    [Tooltip("Seconds an order stays up before it disappears unfilled.")]
    public float orderTime = 35f;
    [Tooltip("Seconds between new orders. A cleared board only waits Order Min Gap.")]
    public float orderInterval = 10f;
    [Tooltip("Shortest wait for a new order after one is filled or runs out.")]
    public float orderMinGap = 1f;
    [Tooltip("Most orders up at once, per gate. The HUD needs at least this many cards for every gate.")]
    public int maxOrders = 5;
    [Tooltip("Share of orders that ask for the item wrapped: 0 is none, 0.5 is about half, 1 is all. A " +
             "wrapped item only fills an order that asks for it, and an unwrapped one only an order that " +
             "doesn't. Needs a WrappingMachine and its input station.")]
    [Range(0f, 1f)] public float orderWrapChance;
    [Tooltip("Share of orders that ask for a VIP tag. Matched both ways, like wrapping. Needs a TagMachine and " +
             "its input station.")]
    [Range(0f, 1f)] public float orderTagChance;

    public int CalculateStars(int score)
    {
        if (score >= star3Score) return 3;
        if (score >= star2Score) return 2;
        if (score >= star1Score) return 1;
        return 0;
    }

    private void OnValidate()
    {
        gameTime = Mathf.Max(1f, gameTime);
        orderTime = Mathf.Max(1f, orderTime);
        orderInterval = Mathf.Max(0.5f, orderInterval);
        orderMinGap = Mathf.Max(0f, orderMinGap);
        maxOrders = Mathf.Max(1, maxOrders);
        spawnInterval = Mathf.Max(0.05f, spawnInterval);
        maxActiveLuggage = Mathf.Max(1, maxActiveLuggage);

        star1Score = Mathf.Max(0, star1Score);
        star2Score = Mathf.Max(star1Score, star2Score);
        star3Score = Mathf.Max(star2Score, star3Score);

        if (string.IsNullOrWhiteSpace(levelId))
            levelId = name.ToLowerInvariant().Replace(' ', '-');
    }
}
