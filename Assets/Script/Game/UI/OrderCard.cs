using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One order on the HUD: a hanging monitor with the item to deliver, what it still needs done to it,
// its gate and its timer. Everything is authored in Order Card.prefab; this picks sprites, shows or
// hides the ingredients, and moves the monitor.
//
// The card root is only a slot in the row: its width is what pushes the other cards along. The
// monitor hangs free inside it, pivoted at the top of its pole, so it can drop, swing and rise
// without the layout pulling it back.
public class OrderCard : MonoBehaviour
{
    // How one item type looks in each finished state.
    [Serializable]
    private class ItemIcons
    {
        public ItemType item;
        public Sprite plain;
        public Sprite tagged;
        public Sprite wrapped;
        public Sprite taggedAndWrapped;

        public Sprite Get(bool isTagged, bool isWrapped)
        {
            if (isTagged)
                return isWrapped ? taggedAndWrapped : tagged;
            return isWrapped ? wrapped : plain;
        }
    }

    private enum State { Free, Arriving, Waiting, Leaving }

    [Header("Content")]
    [SerializeField] private Image itemIcon;
    [Tooltip("One entry per item type an order can ask for.")]
    [SerializeField] private ItemIcons[] itemIcons = new ItemIcons[0];
    [Tooltip("Holds the ingredients. Hidden when the item needs none, which narrows the monitor.")]
    [SerializeField] private GameObject ingredients;
    [SerializeField] private GameObject tagIngredient;
    [SerializeField] private GameObject wrapperIngredient;
    [SerializeField] private TMP_Text gateNumber;
    [Tooltip("Bar inside the timer track, anchored to its left edge. Its right anchor shrinks " +
             "toward the left as the order runs out.")]
    [SerializeField] private Image timerFill;

    [Header("Slot")]
    [Tooltip("The card root's layout element. Its width is this card's place in the row.")]
    [SerializeField] private LayoutElement slot;
    [SerializeField] private RectTransform monitor;
    [Tooltip("Room left of the monitor for the gate tab that hangs off it.")]
    [SerializeField, Min(0f)] private float tabOverhang = 34f;
    [Tooltip("Gap to the next card.")]
    [SerializeField, Min(0f)] private float gapAfter = 8f;

    [Header("Motion")]
    [Tooltip("How far above its place the monitor starts and ends: enough to be off the screen.")]
    [SerializeField, Min(0f)] private float hiddenHeight = 230f;
    [SerializeField, Min(0.01f)] private float dropTime = 0.45f;
    [Tooltip("How far past its place the drop goes before it settles. 1.7 is about 10%; 0 is no bump.")]
    [SerializeField, Min(0f)] private float dropBump = 1.7f;
    [Tooltip("How long an order that ran out shakes before its monitor goes back up. A filled one goes straight up.")]
    [SerializeField, Min(0.01f)] private float shakeTime = 0.25f;
    [Tooltip("Degrees either way.")]
    [SerializeField, Min(0f)] private float ranOutShake = 5f;
    [SerializeField, Min(0.01f)] private float riseTime = 0.25f;

    [Header("Running Out")]
    [Tooltip("Share of the time left below which the bar has turned to the low colour and the monitor sways.")]
    [SerializeField, Range(0f, 1f)] private float lowTime = 0.25f;
    [SerializeField] private Color lowColor = new(0.93f, 0.27f, 0.2f);
    [Tooltip("Degrees either way.")]
    [SerializeField, Min(0f)] private float lowSway = 1.5f;

    private State state;
    private float stateTime;
    private float slotWidth;
    private float restX;
    private bool wasFilled;
    private Color fullColor;
    private DeliveryGate gate;

    // The order on this card; null once it's leaving or free.
    public DeliveryGate.Order Order { get; private set; }
    public int GateNumber => gate != null ? gate.Number : 0;
    public bool IsFree => state == State.Free;
    public bool IsLeaving => state == State.Leaving;

    private void Awake() => fullColor = timerFill.color;

    public void Show(DeliveryGate fromGate, DeliveryGate.Order order)
    {
        gate = fromGate;
        Order = order;

        ItemIcons icons = Array.Find(itemIcons, entry => entry.item == order.Item);
        if (icons == null)
            Debug.LogError($"{nameof(OrderCard)} has no icons for {order.Item}.", this);
        else
            itemIcon.sprite = icons.Get(order.NeedsTag, order.NeedsWrap);

        tagIngredient.SetActive(order.NeedsTag);
        wrapperIngredient.SetActive(order.NeedsWrap);
        ingredients.SetActive(order.NeedsTag || order.NeedsWrap);
        gateNumber.text = gate.Number.ToString("00");
        gameObject.SetActive(true);

        // The monitor sizes itself to what's showing, and the slot follows it.
        LayoutRebuilder.ForceRebuildLayoutImmediate(monitor);
        slotWidth = tabOverhang + monitor.rect.width + gapAfter;
        restX = tabOverhang + monitor.rect.width * 0.5f;

        Enter(State.Arriving);
        Animate();
    }

    // The order is gone from its gate: rise out of the screen, after a shake if it ran out.
    public void Leave()
    {
        wasFilled = Order.IsFilled;
        Order = null;
        Enter(State.Leaving);
    }

    // Scaled time, like the orders themselves, so pause and the end of the round freeze the cards.
    private void Update()
    {
        stateTime += Time.deltaTime;
        Animate();
    }

    private void Enter(State next)
    {
        state = next;
        stateTime = 0f;
    }

    private void Animate()
    {
        switch (state)
        {
            case State.Arriving:
                float drop = Mathf.Clamp01(stateTime / dropTime);
                // The row opens up in the first half, so the cards beside it are clear before it lands.
                Pose(Mathf.SmoothStep(0f, 1f, drop * 2f), hiddenHeight * (1f - EaseOutBack(drop, dropBump)));
                DrainTimer();
                if (drop >= 1f)
                    Enter(State.Waiting);
                break;

            case State.Waiting:
                bool isLow = TimeLeft < lowTime;
                Pose(1f, 0f, isLow ? Mathf.Sin(stateTime * 8f) * lowSway : 0f);
                DrainTimer();
                break;

            case State.Leaving:
                float shake = wasFilled ? 1f : Mathf.Clamp01(stateTime / shakeTime);
                float rise = Mathf.Clamp01((stateTime - (wasFilled ? 0f : shakeTime)) / riseTime);
                Pose(1f - Mathf.SmoothStep(0f, 1f, rise),
                     hiddenHeight * rise * rise,
                     Mathf.Sin(shake * Mathf.PI * 6f) * ranOutShake * (1f - shake));
                if (rise >= 1f)
                {
                    Enter(State.Free);
                    gameObject.SetActive(false);
                }
                break;
        }
    }

    private float TimeLeft => Mathf.Clamp01(Order.TimeLeft / gate.OrderTime);

    private void DrainTimer()
    {
        timerFill.rectTransform.anchorMax = new Vector2(TimeLeft, 1f);
        timerFill.color = Color.Lerp(lowColor, fullColor, Mathf.InverseLerp(lowTime, lowTime + 0.15f, TimeLeft));
    }

    private void Pose(float slotShare, float height, float angle = 0f)
    {
        slot.preferredWidth = slotWidth * slotShare;
        monitor.anchoredPosition = new Vector2(restX, height);
        monitor.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // 0 to 1, running past 1 near the end and settling back.
    private static float EaseOutBack(float t, float bump)
    {
        float back = t - 1f;
        return 1f + (bump + 1f) * back * back * back + bump * back * back;
    }
}
