using System;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;

internal sealed class LegacyHttpsDotSegmentException : Exception
{
    internal LegacyHttpsDotSegmentException(string name)
        : base($"The legacy catalog cannot represent '{name}' as a child of an HTTPS path.")
    {
        Data[LegacyWriteErrorData.HttpsDotSegment] = name;
    }
}
