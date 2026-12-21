using System;
using System.Linq;
using ModelContextProtocol;
using Talk2Tia.Core.Openness;
using Xunit;

namespace Talk2Tia.Tests;

[Collection(OpennessCollection.Name)]
public sealed class CodeTransferTests
{
    [Fact]
    public void Declared_objects_are_extracted_from_scl()
    {
        const string source = """
            TYPE "MotorData"
            VERSION : 0.1
              STRUCT
                Speed : Real;
              END_STRUCT;
            END_TYPE

            FUNCTION_BLOCK "Motor"
            { S7_Optimized_Access := 'TRUE' }
            VAR_INPUT Start : Bool; END_VAR
            BEGIN
              ;
            END_FUNCTION_BLOCK

            FUNCTION Scale : Real
            BEGIN
              Scale := 1.0;
            END_FUNCTION

            DATA_BLOCK "Motor_DB"
            "Motor"
            BEGIN
            END_DATA_BLOCK
            """;

        var declared = CodeTransfer.DeclaredObjects(source);

        Assert.Equal(
            new[] { ("TYPE", "MotorData"), ("FUNCTION_BLOCK", "Motor"), ("FUNCTION", "Scale"), ("DATA_BLOCK", "Motor_DB") },
            declared.ToArray());
    }

    [Theory]
    [InlineData("{\n    S7_Optimized := \"TRUE\"\n}\nTYPE \"MotorData\"\n    STRUCT\n    END_STRUCT;\nEND_TYPE", true)]
    [InlineData("{\n    S7_PreferredLanguage := \"LAD\"\n}\nFUNCTION_BLOCK \"FB_Motor\"\nEND_FUNCTION_BLOCK", false)]
    public void Library_documents_are_classified_as_block_or_plc_data_type(string document, bool expected)
    {
        Assert.Equal(expected, LibraryLink.DocumentDeclaresPlcDataType(document));
    }

    [Theory]
    [InlineData("{\n    S7_Version := \"0.1\"\n}\nFUNCTION_BLOCK \"FB_Motor\"\n    VAR_INPUT\n    END_VAR\nEND_FUNCTION_BLOCK", "FUNCTION_BLOCK \"FB_MotorT\"")]
    [InlineData("TYPE MotorData\n    STRUCT\n    END_STRUCT;\nEND_TYPE", "TYPE \"FB_MotorT\"")]
    public void Library_document_declaration_is_renamed(string document, string expected)
    {
        var renamed = LibraryLink.RenameDeclaration(document, "FB_MotorT");
        Assert.Contains(expected, renamed);
        Assert.Single(CodeTransfer.DeclaredObjects(renamed));
    }

    [Fact]
    public void Simatic_ml_names_include_blocks_and_plc_data_types()
    {
        const string xml = """
            <Document>
              <SW.Blocks.FB ID="0"><AttributeList><Name>FB_Motor</Name></AttributeList></SW.Blocks.FB>
              <SW.Types.PlcStruct ID="1"><AttributeList><Name>MotorData</Name></AttributeList></SW.Types.PlcStruct>
            </Document>
            """;

        Assert.Equal(new[] { "FB_Motor", "MotorData" }, BlockSnapshot.NamesInXml(xml).ToArray());
    }

    [Fact]
    public void End_keywords_are_not_mistaken_for_declarations()
    {
        var declared = CodeTransfer.DeclaredObjects("END_FUNCTION_BLOCK\nEND_TYPE\n// FUNCTION_BLOCK in a comment line start is fine\n");
        Assert.DoesNotContain(declared, d => d.Name == "in");
    }

    [Theory]
    [InlineData("TYPE \"A\"\nEND_TYPE", ".udt")]
    [InlineData("DATA_BLOCK \"D\"\nEND_DATA_BLOCK", ".db")]
    [InlineData("FUNCTION_BLOCK \"F\"\nEND_FUNCTION_BLOCK\nTYPE \"A\"\nEND_TYPE", ".scl")]
    public void Source_extension_is_inferred(string source, string expected)
    {
        Assert.Equal(expected, CodeTransfer.NormalizeSourceExtension("auto", source));
    }

    [Fact]
    public void Unknown_source_kind_is_rejected()
    {
        Assert.Throws<McpException>(() => CodeTransfer.NormalizeSourceExtension("cpp", "FUNCTION F : Void END_FUNCTION"));
    }

    [Fact]
    public void Unsafe_file_names_are_sanitized()
    {
        Assert.Equal("Motor_Conveyor_1_", CodeTransfer.SafeFileName("Motor/Conveyor:1?"));
    }

    [Theory]
    [InlineData("A\nB\n\nC", "A\r\nB\r\n\r\nC")]
    [InlineData("A\r\nB\rC\n", "A\r\nB\r\nC\r\n")]
    [InlineData("A\r\nB\r\n", "A\r\nB\r\n")]
    public void Documents_are_written_with_crlf_line_ends(string text, string expected)
    {
        Assert.Equal(expected, CodeTransfer.WithCrLf(text));
    }

    [Fact]
    public void Written_documents_keep_their_indentation_and_get_crlf()
    {
        using var ws = new Workspace();
        var (dir, name) = CodeTransfer.WriteDocuments("FB/A", "NETWORK\n        IF #A THEN\n            #B := TRUE;\n        END_IF;\nEND_NETWORK", "texts:\n- id: 1", ws);

        Assert.Equal("FB_A", name);
        Assert.Equal("NETWORK\r\n        IF #A THEN\r\n            #B := TRUE;\r\n        END_IF;\r\nEND_NETWORK",
            System.IO.File.ReadAllText(System.IO.Path.Combine(dir.FullName, "FB_A.s7dcl")));
        Assert.Equal("texts:\r\n- id: 1", System.IO.File.ReadAllText(System.IO.Path.Combine(dir.FullName, "FB_A.s7res")));
    }

    [Fact]
    public void Missing_document_names_both_parameters()
    {
        var error = Assert.Throws<McpException>(() => CodeTransfer.ContentOrFile(null, null, ".s7dcl document", "document", "documentPath"));
        Assert.Contains("'documentPath'", error.Message);
    }

    [Fact]
    public void Large_content_is_truncated_when_returned_inline()
    {
        var big = new string('x', CodeTransfer.MaxInlineChars + 10);
        var delivered = CodeTransfer.Deliver(new[] { new TextFile("a.scl", big) }, null);
        var json = Json.Serialize(delivered);
        Assert.Contains("\"truncated\":true", json);
    }
}
