/// <summary>Anything in the world the player can use with E. The player does not need to know what it is.</summary>
public interface IInteractable
{
    /// <summary>What using it does, shown to the player while aiming at it.</summary>
    string Prompt { get; }

    /// <summary>Called once when the player uses it.</summary>
    void Interact();
}
