namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdDuplicateNodeException(string key)
    : InvalidLegacyScdBinaryException($"duplicate node key '{key}'");
