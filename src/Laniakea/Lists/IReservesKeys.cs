namespace Laniakea.Lists;

/// <summary>A control that must know the menu and panic keys: a bind, or a list whose items hold binds.</summary>
internal interface IReservesKeys
{
    void Reserve(Key menu, Key panic);
}