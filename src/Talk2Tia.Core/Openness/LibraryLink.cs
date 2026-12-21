using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ModelContextProtocol;
using Siemens.Engineering;
using Siemens.Engineering.Library.Types;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Types;

namespace Talk2Tia.Core.Openness;

/// <summary>
/// Connection between PLC objects and library types. Importing a block or type over an existing one (plc_write_*)
/// deletes and recreates it: on a released type instance the new object is no longer connected to the library type,
/// on an instance in test the import fails. Library types are changed with lib_type_write instead.
/// </summary>
internal static class LibraryLink
{
    /// <summary>The library type version the block or PLC data type is an instance of; null for a plain object.</summary>
    public static LibraryTypeVersion? ConnectedVersion(IEngineeringServiceProvider item) =>
        item.GetService<LibraryTypeInstanceInfo>()?.LibraryTypeVersion;

    /// <summary>"Name (type X V1.0.2)" for each existing block or PLC data type in <paramref name="names"/> that is a type instance.</summary>
    public static IReadOnlyList<string> TypeInstances(PlcSoftware plc, IEnumerable<string> names)
    {
        var found = new List<string>();
        foreach (var name in names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(System.StringComparer.OrdinalIgnoreCase))
        {
            IEngineeringServiceProvider? item = Locator.TryFindBlock(plc, name);
            item ??= Locator.AllTypes(plc.TypeGroup).Select(t => t.Type).FirstOrDefault(t => Locator.NameEquals(t.Name, name));
            if (item is not null && ConnectedVersion(item) is { } version)
            {
                found.Add($"{name} (library type '{version.TypeObject.Name}' V{version.VersionNumber}, {version.State})");
            }
        }

        return found;
    }

    /// <summary>
    /// Refuses to overwrite library type instances, unless <paramref name="allowDetach"/> is set: the import would
    /// disconnect them from the library (released instance) or fail (instance in test).
    /// </summary>
    public static void EnsureNotTypeInstances(PlcSoftware plc, IEnumerable<string> names, bool allowDetach)
    {
        if (allowDetach)
        {
            return;
        }

        var instances = TypeInstances(plc, names);
        if (instances.Count > 0)
        {
            throw new McpException(
                $"These objects are instances of library types: {string.Join(", ", instances)}. Writing them here would " +
                "replace them with plain blocks, disconnected from the library. Change the type with lib_type_write instead " +
                "(it creates the new type version from the edited document and keeps every instance connected). " +
                "Only to disconnect the object from the library on purpose, call again with allowLibraryDetach=true.");
        }
    }

    /// <summary>
    /// Target test environment that Openness expects when it creates a library type or a version from documents: the
    /// program block folder for block types, the PLC data type folder for PLC data types (not the PLC software).
    /// </summary>
    public static IEngineeringObject TestEnvironment(PlcSoftware plc, bool plcDataType) =>
        plcDataType ? plc.TypeGroup : plc.BlockGroup;

    /// <summary>
    /// Test environment for a new version of <paramref name="type"/>: the group of its instance in <paramref name="plc"/>
    /// (the in-work instance first), so that TIA Portal replaces that instance where it is. With the PLC root folder as
    /// environment, TIA Portal recreated an instance kept in a group at the root, or failed with "already exists".
    /// Without an instance in the PLC: the root folder.
    /// </summary>
    public static IEngineeringObject TestEnvironment(PlcSoftware plc, LibraryType type)
    {
        var instance = type.Versions
            .OrderByDescending(v => v.State == LibraryTypeVersionState.InWork)
            .SelectMany(v => v.FindInstances(plc))
            .Select(i => i.LibraryTypeInstance)
            .FirstOrDefault();
        return instance switch
        {
            PlcBlock block when block.Parent is PlcBlockGroup group => group,
            PlcType plcType when plcType.Parent is PlcTypeGroup group => group,
            _ => TestEnvironment(plc, IsPlcDataType(type)),
        };
    }

    /// <summary>True when the documents describe a PLC data type (TYPE ... END_TYPE) rather than a block.</summary>
    public static bool IsPlcDataType(LibraryType type) => type is PlcTypeLibraryType;

    public static bool DocumentDeclaresPlcDataType(string document) =>
        CodeTransfer.DeclaredObjects(document).Any(d => d.Kind == "TYPE");

    private static readonly Regex Declaration = new(
        @"^(?<head>\s*(FUNCTION_BLOCK|FUNCTION|ORGANIZATION_BLOCK|DATA_BLOCK|TYPE)\s+)(""[^""]+""|[A-Za-z_]\w*)",
        RegexOptions.Multiline | RegexOptions.IgnoreCase);

    /// <summary>Renames the object declared in a SIMATIC SD document (first declaration only).</summary>
    public static string RenameDeclaration(string document, string newName) =>
        Declaration.Replace(document, m => m.Groups["head"].Value + "\"" + newName + "\"", 1);

    /// <summary>Renames exported documents (oldBase.s7dcl/.s7res -> newBase.*) and the object they declare.</summary>
    public static void RenameDocuments(DirectoryInfo directory, string oldBase, string newBase, string newName)
    {
        foreach (var file in directory.GetFiles(oldBase + ".*"))
        {
            var text = CodeTransfer.ReadText(file);
            if (file.Extension.Equals(".s7dcl", System.StringComparison.OrdinalIgnoreCase))
            {
                text = RenameDeclaration(text, newName);
            }

            File.WriteAllText(Path.Combine(directory.FullName, newBase + file.Extension), CodeTransfer.WithCrLf(text), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            if (!file.Name.Equals(newBase + file.Extension, System.StringComparison.OrdinalIgnoreCase))
            {
                file.Delete();
            }
        }
    }
}
