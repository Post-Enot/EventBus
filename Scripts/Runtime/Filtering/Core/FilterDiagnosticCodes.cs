namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Стабильные коды диагностик.</summary>
    public static class FilterDiagnosticCodes
    {
        public const string EmptyExpression = "EMPTY_EXPRESSION";
        public const string RootNotCall = "ROOT_NOT_CALL";
        public const string InvalidCharacter = "INVALID_CHARACTER";
        public const string UnterminatedString = "UNTERMINATED_STRING";
        public const string UnterminatedCharacter = "UNTERMINATED_CHARACTER";
        public const string InvalidEscape = "INVALID_ESCAPE";
        public const string InvalidNumber = "INVALID_NUMBER";
        public const string LiteralRange = "LITERAL_RANGE";
        public const string LiteralSuffix = "LITERAL_SUFFIX";
        public const string UnexpectedToken = "UNEXPECTED_TOKEN";
        public const string UnexpectedEnd = "UNEXPECTED_END";
        public const string ExpectedToken = "EXPECTED_TOKEN";
        public const string ExpectedOperand = "EXPECTED_OPERAND";
        public const string UnknownFunction = "UNKNOWN_FUNCTION";
        public const string AmbiguousFunction = "AMBIGUOUS_FUNCTION";
        public const string ArityMismatch = "ARITY_MISMATCH";
        public const string ArgumentType = "ARGUMENT_TYPE";
        public const string ExpectedBool = "EXPECTED_BOOL";
        public const string InvalidFunctionSignature = "INVALID_FUNCTION_SIGNATURE";
        public const string TooComplex = "TOO_COMPLEX";
        public const string DuplicateFunction = "DUPLICATE_FUNCTION";
        public const string FunctionThrew = "FUNCTION_THREW";
        public const string NotApplicable = "NOT_APPLICABLE";
    }
}
