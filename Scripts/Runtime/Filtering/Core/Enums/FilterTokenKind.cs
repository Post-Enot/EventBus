namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Вид лексемы языка фильтров.</summary>
    internal enum FilterTokenKind
    {
        End,
        Identifier,
        Literal,
        LeftParen,
        RightParen,
        Comma
    }
}
