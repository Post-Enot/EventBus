#nullable enable

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Кандидат автодополнения.</summary>
    public readonly struct FilterCompletionItem
    {
        public FilterCompletionItem(
            string name,
            string signature,
            string? description,
            FilterCompletionKind kind,
            int argumentCount)
        {
            Name = name;
            Signature = signature;
            Description = description;
            Kind = kind;
            ArgumentCount = argumentCount;
        }

        public string Name { get; }
        public string Signature { get; }
        public string? Description { get; }
        public FilterCompletionKind Kind { get; }
        public int ArgumentCount { get; }
    }
}
