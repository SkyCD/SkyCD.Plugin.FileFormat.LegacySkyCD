using System;
using System.Collections.Generic;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyHttpsDotSegmentException(string name)
    : Exception($"The legacy catalog cannot represent '{name}' as a child of an HTTPS path."), IExceptionTranslationArguments
{
    public IReadOnlyList<object> TranslationArguments { get; } = [name];
}
