namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Результат подстановки кандидата.</summary>
    public readonly struct FilterCompletionApply
    {
        public FilterCompletionApply(string text, int caret)
        {
            Text = text;
            Caret = caret;
        }

        public string Text { get; }
        public int Caret { get; }
    }
}
