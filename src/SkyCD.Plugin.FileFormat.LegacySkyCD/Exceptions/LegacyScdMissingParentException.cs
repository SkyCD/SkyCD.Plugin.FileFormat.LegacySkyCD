namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdMissingParentException(string key)
    : InvalidLegacyScdBinaryException($"missing parent node '{key}'");
