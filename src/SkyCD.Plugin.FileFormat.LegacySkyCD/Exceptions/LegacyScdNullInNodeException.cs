namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdNullInNodeException()
    : InvalidLegacyScdBinaryException("null character in node");
