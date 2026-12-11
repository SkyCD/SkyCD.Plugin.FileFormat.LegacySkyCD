namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdTruncatedHeaderException()
    : InvalidLegacyScdBinaryException("truncated header");
