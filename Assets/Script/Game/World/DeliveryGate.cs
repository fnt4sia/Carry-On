using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// The gate, Overcooked-style. Orders queue on the HUD's top-left, each asking for one item — a
// luggage or a box, wrapped or not, VIP-tagged or not — with its own timer. Any item that enters the booth's trigger is taken at once:
// if an order wants that item, the oldest such order is filled and pays scoreCorrectDelivery; if
// none does, the item still goes, for nothing. An order whose timer runs out just disappears.
// Nothing subtracts points.
//
// Which items orders ask for, how long each lasts, how often a new one comes and how many can be
// up at once are level rules on LevelConfig. The trigger is a collider on this object.
//
// A level can have several gates. Each runs its own orders, and its number tells them apart on the
// HUD cards and on the sign over its door.
public class DeliveryGate : MonoBehaviour
{
    public class Order
    {
        public Order(ItemType item, bool needsWrap, bool needsTag, float timeLeft)
        {
            Item = item;
            NeedsWrap = needsWrap;
            NeedsTag = needsTag;
            TimeLeft = timeLeft;
        }

        public ItemType Item { get; }
        public bool NeedsWrap { get; }
        public bool NeedsTag { get; }
        public float TimeLeft { get; set; }
        // Set as it's filled; an order that ran out never is.
        public bool IsFilled { get; set; }
    }

    [Tooltip("Seconds after GO before the first order.")]
    [SerializeField, Min(0f)] private float firstOrderDelay = 1f;
    [Tooltip("This gate's number on its HUD cards and its label. Each gate in a scene needs its own.")]
    [SerializeField, Min(1)] private int number = 1;
    [Tooltip("Gate Sign prefab over the door, facing the way the door does. Shown only when the scene has more than one gate.")]
    [SerializeField] private GameObject numberSign;
    [Tooltip("Number on the sign, written the way the order cards write it.")]
    [SerializeField] private TMP_Text numberLabel;

    private readonly List<Order> orders = new();
    private LevelConfig config;
    private float nextOrderIn;

    public int Number => number;
    public IReadOnlyList<Order> Orders => orders;
    public float OrderTime => config != null ? config.orderTime : 1f;

    // Raised when an order is added, filled or runs out, so the HUD redraws its cards. The timer
    // bars are the only thing it reads every frame.
    public event Action OrdersChanged;

    private void Start()
    {
        config = LevelContext.CurrentConfig;
        if (config == null)
            Debug.LogError($"{nameof(DeliveryGate)} '{name}' needs an active {nameof(LevelContext)}.", this);
        else if (config.orderItems == null || config.orderItems.Count == 0)
            Debug.LogError($"{nameof(DeliveryGate)} '{name}': '{config.name}' has no orderItems, so no order can be made.", this);

        nextOrderIn = firstOrderDelay;
        ShowNumberSign();
    }

    // One gate needs no number.
    private void ShowNumberSign()
    {
        if (numberSign == null)
            return;

        numberSign.SetActive(FindObjectsByType<DeliveryGate>(FindObjectsSortMode.None).Length > 1);
        if (numberLabel != null)
            numberLabel.text = number.ToString("00");
    }

    // Scaled time: pause and the end of the round run at time scale 0, so orders neither arrive nor
    // run out then.
    private void Update()
    {
        if (config == null || config.orderItems == null || config.orderItems.Count == 0)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f || GameManager.IsWaitingToStart)
            return;

        bool changed = false;

        for (int i = orders.Count - 1; i >= 0; i--)
        {
            orders[i].TimeLeft -= dt;
            if (orders[i].TimeLeft > 0f)
                continue;

            RemoveOrder(i);
            changed = true;
            AudioManager.Instance?.PlaySFX(Sfx.Wrong);
        }

        nextOrderIn -= dt;

        if (nextOrderIn <= 0f && orders.Count < config.maxOrders)
        {
            ItemType item = config.orderItems[UnityEngine.Random.Range(0, config.orderItems.Count)];
            bool needsWrap = UnityEngine.Random.value < config.orderWrapChance;
            bool needsTag = UnityEngine.Random.value < config.orderTagChance;
            orders.Add(new Order(item, needsWrap, needsTag, config.orderTime));
            nextOrderIn = config.orderInterval;
            changed = true;
        }

        if (changed)
            OrdersChanged?.Invoke();
    }

    // A new order comes every orderInterval. An emptied board doesn't wait that long, but no order ever
    // comes within orderMinGap of one leaving.
    private void RemoveOrder(int index)
    {
        orders.RemoveAt(index);
        nextOrderIn = orders.Count == 0 ? config.orderMinGap : Mathf.Max(nextOrderIn, config.orderMinGap);
    }

    private void OnTriggerEnter(Collider other)
    {
        // An item can have more than one collider; IsDelivered makes sure it's only taken once.
        if (!Luggage.TryGetFromCollider(other, out Luggage item) || item.IsDelivered)
            return;

        item.IsDelivered = true;

        // Orders are added at the back and all last the same time, so the first match is the
        // one closest to running out. A station material never fills an order, whatever its type.
        // Wrapping and the tag have to match what the order shows, both ways.
        int index = item.TryGetComponent(out StationMaterial _)
            ? -1
            : orders.FindIndex(order => order.Item == item.type
                                        && order.NeedsWrap == item.IsWrapped
                                        && order.NeedsTag == item.IsTagged);
        if (index >= 0)
        {
            orders[index].IsFilled = true;
            RemoveOrder(index);
            // GameManager plays the Score sound whenever points are added.
            RoundScoreContext.TryRecordDelivery(config.scoreCorrectDelivery);
            OrdersChanged?.Invoke();
        }
        else
        {
            AudioManager.Instance?.PlaySFX(Sfx.Wrong);
        }

        // Drops whoever is carrying it and sends it back to the pool.
        item.DestroyLuggage();
    }
}
