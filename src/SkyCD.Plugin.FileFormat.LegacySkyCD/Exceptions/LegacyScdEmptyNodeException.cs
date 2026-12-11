namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdEmptyNodeException()
    : InvalidLegacyScdBinaryException("empty node key or text");
