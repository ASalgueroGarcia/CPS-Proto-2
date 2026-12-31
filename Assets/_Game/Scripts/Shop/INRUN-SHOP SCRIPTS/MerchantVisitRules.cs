/// <summary>What the Interact press does in the merchant's room.</summary>
public enum MerchantAction
{
    None,
    Talk,
    TalkThenShop,
    Shop
}

/// <summary>
/// The first press of a visit always greets: the merchant talks and then opens the shop. After that
/// it depends on where the player stands: by the merchant they talk, by the shop they buy.
/// </summary>
public static class MerchantVisitRules
{
    public static MerchantAction Resolve(bool nearMerchant, bool nearShop, bool canTalk, bool talkedThisVisit, bool shopAvailable)
    {
        if (!nearMerchant && !nearShop) return MerchantAction.None;

        if (canTalk && !talkedThisVisit && shopAvailable) return MerchantAction.TalkThenShop;
        if (nearMerchant && canTalk) return MerchantAction.Talk;
        return shopAvailable ? MerchantAction.Shop : MerchantAction.None;
    }
}
