using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ModelContextProtocol;
using Talk2Tia.Core.Configuration;
using Talk2Tia.Core.Openness;
using Talk2Tia.Core.Tools;
using Talk2Tia.Core.Updates;
using Xunit;
using Xunit.Abstractions;

namespace Talk2Tia.Tests;

/// <summary>
/// End-to-end round trips of LAD blocks with SCL networks against a real TIA Portal V21 (TALK2TIA_E2E_DIR, see
/// <see cref="LibraryTypeWriteTests"/>): writing an exported document back, as a plain block or as a library type
/// version, must give the same document and keep the block in its group.
/// </summary>
[Collection(OpennessCollection.Name)]
public sealed class SclNetworkRoundTripTests(ITestOutputHelper output)
{
    private const string Cpu = "OrderNumber:6ES7 513-1AL02-0AB0/V2.9";
    private const string Group = "Parts/Tools";

    /// <summary>SCL network as TIA Portal exports it: document indentation 8, nested lines 12, an empty line.</summary>
    private const string Network = "        IF #Start THEN\n            #Run := TRUE;\n        \n            #Mode := 1;\n        END_IF;";

    [Fact]
    public async Task Scl_networks_and_groups_survive_a_round_trip()
    {
        var root = Environment.GetEnvironmentVariable("TALK2TIA_E2E_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            return;
        }

        using var tia = new TiaSession();
        var portal = new PortalTools(tia, new UpdateService(Talk2TiaConfig.Parse("{}")));
        await portal.Start(withUserInterface: false);

        var project = new ProjectTools(tia);
        var hardware = new HardwareTools(tia);
        var blocks = new BlockTools(tia);
        var library = new LibraryTools(tia);
        try
        {
            await project.Create(Path.Combine(root!, "scl_" + DateTime.Now.ToString("HHmmss")), "SclRoundTrip");
            await hardware.CreateDevice(Cpu, "PLC_1", "PLC_1");
            await hardware.CreateDevice(Cpu, "PLC_2", "PLC_2");

            // MCP clients pass the documents with LF line ends: every write must keep the indentation.
            await blocks.WriteDocument("FB_Plain", Document("FB_Plain"), plc: "PLC_1", group: Group, showDiff: false);
            var plain = await ReadDocument(blocks, "FB_Plain", "PLC_1");
            Assert.Equal(Network, Body(plain));

            // Overwriting without 'group' replaces the block in its group, unchanged.
            await blocks.WriteDocument("FB_Plain", Lf(plain), plc: "PLC_1", overwrite: true, showDiff: false);
            Assert.Equal(Network, Body(await ReadDocument(blocks, "FB_Plain", "PLC_1")));
            Assert.Equal(Group + "/FB_Plain", await BlockPath(blocks, "FB_Plain", "PLC_1"));

            // lib_create_type_from_block: the new instance has the code of the source.
            await library.CreateTypeFromBlock("FB_Plain", typeName: "FB_FromBlock", plc: "PLC_1");
            Assert.Equal(Network, Body(await ReadDocument(blocks, "FB_FromBlock", "PLC_1")));

            // lib_import_type from an LF file creates the type and its test instance in PLC_1.
            var documents = Directory.CreateDirectory(Path.Combine(root!, "scl_docs_" + DateTime.Now.ToString("HHmmss")));
            File.WriteAllText(Path.Combine(documents.FullName, "FB_Typed.s7dcl"), Document("FB_Typed"));
            Log(await library.ImportType(documents.FullName, "FB_Typed", plc: "PLC_1"));
            Assert.Equal(Network, Body(await ReadDocument(blocks, "FB_Typed", "PLC_1")));
            await library.ReleaseType("FB_Typed", version: "1.0.0");

            // An instance in a group: lib_type_write without and with an in-work version keeps it there, unchanged.
            Log(await library.InstantiateType("FB_Typed", plc: "PLC_2", group: Group));
            var typed = await ReadDocument(blocks, "FB_Typed", "PLC_2");
            Log(await library.WriteType("FB_Typed", Lf(typed), plc: "PLC_2", showDiff: false));
            Assert.Equal(Network, Body(await ReadDocument(blocks, "FB_Typed", "PLC_2")));
            Assert.Equal(Group + "/FB_Typed", await BlockPath(blocks, "FB_Typed", "PLC_2"));

            var file = Path.Combine(documents.FullName, "edited.s7dcl");
            File.WriteAllText(file, Lf(typed).Replace("#Mode := 1;", "#Mode := 2;"));
            Log(await library.WriteType("FB_Typed", plc: "PLC_2", overwrite: true, showDiff: false, documentPath: file));
            var edited = await ReadDocument(blocks, "FB_Typed", "PLC_2");
            Assert.Equal(Network.Replace("#Mode := 1;", "#Mode := 2;"), Body(edited));
            Assert.Equal(Group + "/FB_Typed", await BlockPath(blocks, "FB_Typed", "PLC_2"));

            // Writing the export back changes nothing (it does not drift at every write).
            Log(await library.WriteType("FB_Typed", Lf(edited), plc: "PLC_2", overwrite: true, showDiff: false));
            Assert.Equal(Lf(edited), Lf(await ReadDocument(blocks, "FB_Typed", "PLC_2")));
        }
        finally
        {
            try
            {
                await project.Close(confirm: true);
            }
            catch (McpException ex)
            {
                // No project open (the test failed while creating it): keep the original failure visible.
                output.WriteLine("Cleanup: " + ex.Message);
            }

            await portal.Disconnect(confirm: true);
        }
    }

    /// <summary>The lines between NETWORK and END_NETWORK of the first network, with "\n" line ends.</summary>
    private static string Body(string document)
    {
        var lines = document.Replace("\r\n", "\n").Split('\n');
        var start = Array.FindIndex(lines, l => l.Trim() == "NETWORK");
        var end = Array.FindIndex(lines, l => l.Trim() == "END_NETWORK");
        return string.Join("\n", lines.Skip(start + 1).Take(end - start - 1));
    }

    private static async Task<string> ReadDocument(BlockTools blocks, string name, string plc)
    {
        using var json = JsonDocument.Parse(await blocks.ReadBlock(name, plc: plc, format: "document"));
        return json.RootElement.GetProperty("files").EnumerateArray()
            .First(f => f.GetProperty("name").GetString()!.EndsWith(".s7dcl", StringComparison.OrdinalIgnoreCase))
            .GetProperty("content").GetString()!;
    }

    private static async Task<string?> BlockPath(BlockTools blocks, string name, string plc)
    {
        using var json = JsonDocument.Parse(await blocks.ListBlocks(plc: plc, filter: name));
        return json.RootElement.EnumerateArray()
            .Where(b => b.GetProperty("name").GetString() == name)
            .Select(b => b.GetProperty("path").GetString())
            .FirstOrDefault();
    }

    private void Log(string result) => output.WriteLine(result);

    private static string Lf(string text) => text.Replace("\r\n", "\n");

    private static string Document(string name) => $$"""
        {
            S7_PreferredLanguage := "LAD";
            S7_Optimized := "TRUE";
            S7_Version := "0.1"
        }
        FUNCTION_BLOCK "{{name}}"
            VAR_INPUT
                Start : Bool;
                Mode : Int;
            END_VAR
            VAR_OUTPUT
                Run : Bool;
            END_VAR

            { S7_Language := "SCL" }
            NETWORK
        {{Network}}
            END_NETWORK
        END_FUNCTION_BLOCK
        """.Replace("\r\n", "\n");
}

