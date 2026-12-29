// Wraps an item in plastic, luggage or box alike: one roll of wrapper per item. An item that is
// already wrapped isn't taken.
public class WrappingMachine : Station
{
    public override bool CanAccept(Luggage candidate) => base.CanAccept(candidate) && !candidate.IsWrapped;

    protected override void Process(Luggage processed) => processed.SetWrapped(true);
}
