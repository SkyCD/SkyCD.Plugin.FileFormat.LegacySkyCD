namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdParentCycleException(string key)
    : InvalidLegacyScdBinaryException($"cyclic parent at node '{key}'");
