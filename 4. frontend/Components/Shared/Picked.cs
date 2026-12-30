namespace TalentBridge.Components.Shared;

/// <summary>What was picked in a <c>SearchField</c>: a name of the list with its <paramref name="Item"/>, or, with no item, a typed name that is not in the list.</summary>
public sealed record Picked<TItem>(string Name, TItem? Item) where TItem : class;
