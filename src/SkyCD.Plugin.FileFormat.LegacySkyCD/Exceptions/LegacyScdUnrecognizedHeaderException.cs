namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyScdUnrecognizedHeaderException()
    : InvalidLegacyScdBinaryException("unrecognized binary header");
