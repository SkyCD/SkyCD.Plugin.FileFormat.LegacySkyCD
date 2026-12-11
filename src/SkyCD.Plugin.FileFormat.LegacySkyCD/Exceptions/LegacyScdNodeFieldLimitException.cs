namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdNodeFieldLimitException()
    : InvalidLegacyScdBinaryException("node field exceeds the VB6 string limit");
