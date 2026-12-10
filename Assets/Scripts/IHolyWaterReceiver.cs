/// <summary>
/// Anything that can be given holy water flasks (the player's Holy Water Thrower).
/// Fidelis uses this so he doesn't need to know how the thrower stores its count.
/// </summary>
public interface IHolyWaterReceiver
{
    /// <summary>Adds up to `amount` flasks. Returns false if already full (nothing added).</summary>
    bool TryAddHolyWater(int amount);
}
