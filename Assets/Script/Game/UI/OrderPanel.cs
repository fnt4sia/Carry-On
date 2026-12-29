using System.Linq;
using UnityEngine;

// The row of order cards hanging from the top-left of the screen. Every card is authored in the
// GameHUD prefab; this gives each order a card and tells the card when its order is gone. The cards
// sit in a HorizontalLayoutGroup in the order they came, whatever their gate: when one leaves, those
// right of it slide left, and a new one always goes on the right end.
public class OrderPanel : MonoBehaviour
{
    [SerializeField] private OrderCard[] cards = new OrderCard[0];

    private DeliveryGate[] gates = new DeliveryGate[0];

    private void Start()
    {
        gates = FindObjectsByType<DeliveryGate>(FindObjectsSortMode.None);
        foreach (DeliveryGate gate in gates)
            gate.OrdersChanged += Refresh;

        Refresh();
    }

    private void OnDestroy()
    {
        foreach (DeliveryGate gate in gates)
        {
            if (gate != null)
                gate.OrdersChanged -= Refresh;
        }
    }

    private void Refresh()
    {
        foreach (OrderCard card in cards)
        {
            if (card.Order != null && !gates.Any(gate => gate.Orders.Contains(card.Order)))
                card.Leave();
        }

        foreach (DeliveryGate gate in gates)
        {
            foreach (DeliveryGate.Order order in gate.Orders)
            {
                if (!cards.Any(card => card.Order == order))
                    ShowNew(gate, order);
            }
        }
    }

    private void ShowNew(DeliveryGate gate, DeliveryGate.Order order)
    {
        // A card still on its way out is only taken when no other is free.
        OrderCard card = cards.FirstOrDefault(c => c.IsFree) ?? cards.FirstOrDefault(c => c.IsLeaving);
        if (card == null)
        {
            Debug.LogWarning($"{nameof(OrderPanel)}: more orders than the {cards.Length} cards. Author more cards.", this);
            return;
        }

        card.transform.SetAsLastSibling();
        card.Show(gate, order);
    }
}
