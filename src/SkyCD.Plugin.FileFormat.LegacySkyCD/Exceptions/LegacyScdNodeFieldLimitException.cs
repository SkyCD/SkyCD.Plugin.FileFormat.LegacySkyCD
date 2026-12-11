using System.Collections.Generic;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdNodeFieldLimitException(int byteLimit)
    : InvalidLegacyScdBinaryException("node field exceeds the VB6 string limit"), IExceptionTranslationArguments
{
    public IReadOnlyList<object> TranslationArguments { get; } = [byteLimit];
}
