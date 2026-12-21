namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;

internal static class LegacyLossReasons
{
    internal const string FileFolderConflict = "plugins.fileformat.legacyskycd.data_loss.file_folder_conflict";
    internal const string NormalizedPathCollision = "plugins.fileformat.legacyskycd.data_loss.normalized_path_collision";
    internal const string BlankAncestor = "plugins.fileformat.legacyskycd.data_loss.blank_ancestor";
    internal const string PathCaseCollision = "plugins.fileformat.legacyskycd.data_loss.path_case_collision";
    internal const string SizeShapedPath = "plugins.fileformat.legacyskycd.data_loss.size_shaped_path";
    internal const string NetworkKinds = "plugins.fileformat.legacyskycd.data_loss.network_kinds";
    internal const string ReservedPathSyntax = "plugins.fileformat.legacyskycd.data_loss.reserved_path_syntax";
    internal const string DirectorySizes = "plugins.fileformat.legacyskycd.data_loss.directory_sizes";
    internal const string SizePrecision = "plugins.fileformat.legacyskycd.data_loss.size_precision";
    internal const string BinaryNameEncoding = "plugins.fileformat.legacyskycd.data_loss.binary_name_encoding";
}
