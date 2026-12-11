namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdTruncatedStringLengthException()
    : InvalidLegacyScdBinaryException("truncated string length");
