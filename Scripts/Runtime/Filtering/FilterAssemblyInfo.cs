#nullable enable

using System.Runtime.CompilerServices;

// Тесты пакета лежат в отдельной сборке Tests/Editor и проверяют в том числе внутренние
// типы ядра фильтра (лексер, парсер, биндер) — без доступа к ним тесты были бы только косвенными.
[assembly: InternalsVisibleTo("PostEnot.EventBus.Editor.Tests")]
