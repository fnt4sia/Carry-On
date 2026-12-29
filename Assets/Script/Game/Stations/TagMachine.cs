// Puts a VIP tag on an item, luggage or box alike: one tag per item. An item that already has a tag
// isn't taken.
public class TagMachine : Station
{
    public override bool CanAccept(Luggage candidate) => base.CanAccept(candidate) && !candidate.IsTagged;

    protected override void Process(Luggage processed) => processed.SetTagged(true);
}
