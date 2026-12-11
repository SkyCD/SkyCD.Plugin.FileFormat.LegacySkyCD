using System.IO;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal abstract class InvalidLegacyScdBinaryException(string reason)
    : IOException($"Invalid legacy binary SCD catalog: {reason}.");
