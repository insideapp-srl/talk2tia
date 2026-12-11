using System;
using System.IO;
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
/// End-to-end check of library type editing against a real TIA Portal V21, started without user interface in a new
/// throw-away project created in TALK2TIA_E2E_DIR. Skipped when the variable is not set (it needs TIA Portal and an
/// Openness license and takes a few minutes).
/// </summary>
[Collection(OpennessCollection.Name)]
public sealed class LibraryTypeWriteTests(ITestOutputHelper output)
{
    private const string Cpu = "OrderNumber:6ES7 513-1AL02-0AB0/V2.9";

    private const string V1 = "            Contact( #Start )\n            I_Contact( #Stop )\n            Coil( #Run )";
    private const string V2 = "            Contact( #Start )\n            I_Contact( #Stop )\n            Contact( #Enable )\n            Coil( #Run )";
    private const string V3 = "            Contact( #Start )\n            I_Contact( #Stop )\n            I_Contact( #Enable )\n            Coil( #Run )";
    private const string V4 = "            Contact( #Start )\n            I_Contact( #Stop )\n            I_Contact( #Enable )\n            S_Coil( #Run )";

    [Fact]
    public async Task Library_type_is_changed_without_losing_its_instances()
    {
        var root = Environment.GetEnvironmentVariable("TALK2TIA_E2E_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            return;
        }

        using var tia = new TiaSession();
        var config = Talk2TiaConfig.Parse("{}");
        var portal = new PortalTools(tia, new UpdateService(config));
        await portal.Start(withUserInterface: false);

        var project = new ProjectTools(tia);
        var hardware = new HardwareTools(tia);
        var blocks = new BlockTools(tia);
        var library = new LibraryTools(tia);
        var compile = new CompileTools(tia);
        try
        {
            await project.Create(Path.Combine(root!, DateTime.Now.ToString("HHmmss")), "LibWriteE2E");
            await hardware.CreateDevice(Cpu, "PLC_1", "PLC_1");
            await hardware.CreateDevice(Cpu, "PLC_2", "PLC_2");

            // lib_create_type_from_block creates the type from an existing block.
            await blocks.WriteDocument("FB_Probe", Document(V1).Replace("FB_Motor", "FB_Probe"), plc: "PLC_1", showDiff: false);
            await Assert.ThrowsAsync<McpException>(() => library.CreateTypeFromBlock("FB_Probe", plc: "PLC_1"));
            var probe = Log(await library.CreateTypeFromBlock("FB_Probe", typeName: "FB_ProbeT", plc: "PLC_1"));
            Assert.Equal("FB_ProbeT", probe.GetProperty("created").GetString());
            Assert.Contains("FB_ProbeT", Instances(await library.TypeInfo("FB_ProbeT", plc: "PLC_1")));

            // lib_import_type: new type from documents; the test instance is created in PLC_1 (block folder as environment).
            var documents = Directory.CreateDirectory(Path.Combine(root!, "docs_" + DateTime.Now.ToString("HHmmss")));
            File.WriteAllText(Path.Combine(documents.FullName, "FB_Motor.s7dcl"), Document(V1));
            Log(await library.ImportType(documents.FullName, "FB_Motor", plc: "PLC_1"));
            await library.ReleaseType("FB_Motor", version: "1.0.0");
            Log(await library.InstantiateType("FB_Motor", plc: "PLC_2"));

            // Instance DBs keep the instances referenced (lib_update_project removes unreferenced instances).
            await blocks.CreateInstanceDb("DB_Motor", "FB_Motor", plc: "PLC_1");
            await blocks.CreateInstanceDb("DB_Motor", "FB_Motor", plc: "PLC_2");
            Assert.Contains("1.0.0", Instances(await library.TypeInfo("FB_Motor", plc: "PLC_1")));

            // plc_write_* refuses to replace a type instance.
            var refused = await Assert.ThrowsAsync<McpException>(() =>
                blocks.WriteDocument("FB_Motor", Document(V2), plc: "PLC_1", overwrite: true, showDiff: false));
            Assert.Contains("lib_type_write", refused.Message);
            Assert.Contains("1.0.0", Instances(await library.TypeInfo("FB_Motor", plc: "PLC_1")));

            // lib_type_write: new in-work version, the instance stays connected as test instance, diff returned.
            var written = Log(await library.WriteType("FB_Motor", Document(V2), plc: "PLC_1"));
            Assert.Equal("1.0.1", written.GetProperty("inWorkVersion").GetString());
            Assert.True(written.TryGetProperty("diff", out var diff), "No diff: " + written);
            Assert.Contains("Enable", diff.GetString());
            Assert.Contains("PLC_1: FB:FB_Motor V1.0.1", written.GetProperty("instances").ToString());

            // A pending in-work version is replaced only with overwrite=true.
            await Assert.ThrowsAsync<McpException>(() => library.WriteType("FB_Motor", Document(V3)));
            Log(await library.WriteType("FB_Motor", Document(V3), overwrite: true));
            Assert.Contains("\"Success\"", await compile.Compile("PLC_1"));
            await library.ReleaseType("FB_Motor");
            await library.UpdateProject(types: new[] { "FB_Motor" });
            Assert.Contains("1.0.1", Instances(await library.TypeInfo("FB_Motor", plc: "PLC_2")));

            // Write, release and update in one call; the test PLC is found from the existing instances.
            var oneShot = Log(await library.WriteType("FB_Motor", Document(V4), release: true, comment: "S coil", updateProject: true, showDiff: false));
            Assert.Equal("1.0.2", oneShot.GetProperty("released").GetString());
            Assert.Contains("PLC_1: FB:FB_Motor V1.0.2", oneShot.GetProperty("instances").ToString());
            Assert.Contains("PLC_2: FB:FB_Motor V1.0.2", oneShot.GetProperty("instances").ToString());
            Assert.Contains("S_Coil", await blocks.ReadBlock("FB_Motor", plc: "PLC_2", format: "document"));
            Assert.Contains("\"Success\"", await compile.Compile("PLC_2"));

            // Disconnecting from the library stays possible on explicit request.
            await blocks.WriteDocument("FB_Motor", Document(V1), plc: "PLC_2", overwrite: true, showDiff: false, allowLibraryDetach: true);
            Assert.DoesNotContain("FB_Motor", Instances(await library.TypeInfo("FB_Motor", plc: "PLC_2")));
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

    private static string Document(string rung) => $$"""
        {
            S7_PreferredLanguage := "LAD";
            S7_Optimized := "TRUE";
            S7_Version := "0.1"
        }
        FUNCTION_BLOCK "FB_Motor"
            VAR_INPUT
                Start : Bool;
                Stop : Bool;
                Enable : Bool;
            END_VAR
            VAR_OUTPUT
                Run : Bool;
            END_VAR

            { S7_Language := "LAD" }
            NETWORK
                RUNG wire#powerrail
        {{rung}}
                END_RUNG
            END_NETWORK
        END_FUNCTION_BLOCK
        """;

    /// <summary>The instance lists of all versions in lib_type_info, as "V1.0.0: [...]" lines.</summary>
    private static string Instances(string typeInfo)
    {
        using var json = JsonDocument.Parse(typeInfo);
        var lines = new System.Collections.Generic.List<string>();
        foreach (var version in json.RootElement.GetProperty("versions").EnumerateArray())
        {
            var instances = version.GetProperty("instances");
            if (instances.ValueKind == JsonValueKind.Array && instances.GetArrayLength() > 0)
            {
                lines.Add($"{version.GetProperty("version").GetString()}: {instances}");
            }
        }

        return string.Join("\n", lines);
    }

    private JsonElement Log(string result)
    {
        output.WriteLine(result);
        return JsonDocument.Parse(result).RootElement.Clone();
    }
}
