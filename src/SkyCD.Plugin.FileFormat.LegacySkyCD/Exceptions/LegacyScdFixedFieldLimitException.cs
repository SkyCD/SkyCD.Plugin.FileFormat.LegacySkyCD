namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdFixedFieldLimitException(int length)
    : InvalidLegacyScdBinaryException($"fixed field exceeds its {length}-byte VB6 limit");
