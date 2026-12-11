namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdTruncatedStringException()
    : InvalidLegacyScdBinaryException("truncated string");
