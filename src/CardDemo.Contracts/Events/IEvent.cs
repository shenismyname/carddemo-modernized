using System.Reflection;

namespace CardDemo.Contracts.Events;

public interface IEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAt { get; }
    int Version { get; }
}

public abstract record EventBase : IEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
    public int Version { get; init; } = 1;
}

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class EventTypeAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

public static class EventTypeRegistry
{
    private static readonly IReadOnlyDictionary<string, Type> NameToType;
    private static readonly IReadOnlyDictionary<Type, string> TypeToName;

    static EventTypeRegistry()
    {
        var entries = typeof(EventTypeRegistry).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(IEvent).IsAssignableFrom(t))
            .Select(t => (Type: t, Attr: t.GetCustomAttribute<EventTypeAttribute>()))
            .Where(x => x.Attr is not null)
            .ToArray();

        NameToType = entries.ToDictionary(x => x.Attr!.Name, x => x.Type, StringComparer.Ordinal);
        TypeToName = entries.ToDictionary(x => x.Type, x => x.Attr!.Name);
    }

    public static string GetEventTypeName(Type type) =>
        TypeToName.TryGetValue(type, out var name)
            ? name
            : throw new InvalidOperationException($"Event type '{type.FullName}' is missing [EventType].");

    public static string GetEventTypeName<TEvent>() where TEvent : IEvent =>
        GetEventTypeName(typeof(TEvent));

    public static Type Resolve(string eventTypeName) =>
        NameToType.TryGetValue(eventTypeName, out var type)
            ? type
            : throw new InvalidOperationException($"Unknown event type '{eventTypeName}'.");

    public static IReadOnlyCollection<string> AllEventTypeNames => NameToType.Keys.ToArray();
}
