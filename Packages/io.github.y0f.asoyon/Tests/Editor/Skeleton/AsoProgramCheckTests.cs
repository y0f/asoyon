using System;
using System.IO;
using System.IO.Compression;
using Asoyon.Editor;
using NUnit.Framework;
using VRC.Udon.Common.Interfaces;
using VRC.Udon.Editor;
using SerializationUtility = VRC.Udon.Serialization.OdinSerializer.SerializationUtility;
using DataFormat = VRC.Udon.Serialization.OdinSerializer.DataFormat;

namespace Asoyon.Tests
{
    public class AsoProgramCheckTests
    {
        private const string Data = @".data_start
.export speed
.sync speed, none
speed: %SystemSingle, null
other: %SystemSingle, null
__0_id__param: %SystemInt32, null
__0__intnlparam: %SystemInt32, null
__const_SystemInt32_0: %SystemInt32, null
__const_SystemString_0: %SystemString, null
__gintnl_SystemUInt32_0: %SystemUInt32, null
.data_end
";

        // An event that passes two arguments and its return address to a method, and a method that ends by jumping back.
        private const string Code = @".code_start
.export Call
Call:
PUSH, __const_SystemInt32_0
PUSH, __0_id__param
COPY
PUSH, __const_SystemInt32_0
PUSH, __0__intnlparam
COPY
PUSH, __gintnl_SystemUInt32_0
JUMP, 0x00000040
JUMP, 0xFFFFFFFC
.export Method
Method:
PUSH, __const_SystemString_0
POP
PUSH, speed
POP
JUMP_INDIRECT, __gintnl_SystemUInt32_0
.code_end
";

        // The same program with the method first, the fields and arguments in another order, and other numbers in the names.
        private const string MovedData = @".data_start
other: %SystemSingle, null
__gintnl_SystemUInt32_3: %SystemUInt32, null
__const_SystemString_1: %SystemString, null
__7__intnlparam: %SystemInt32, null
__const_SystemInt32_4: %SystemInt32, null
__2_id__param: %SystemInt32, null
.export speed
.sync speed, none
speed: %SystemSingle, null
.data_end
";

        private const string MovedCode = @".code_start
.export Method
Method:
PUSH, __const_SystemString_1
POP
PUSH, speed
POP
JUMP_INDIRECT, __gintnl_SystemUInt32_3
.export Call
Call:
PUSH, __const_SystemInt32_4
PUSH, __7__intnlparam
COPY
PUSH, __const_SystemInt32_4
PUSH, __2_id__param
COPY
PUSH, __gintnl_SystemUInt32_3
JUMP, 0x00000000
JUMP, 0xFFFFFFFC
.code_end
";

        private static string Asset(string source, string text, uint back, int number = 5, string metadata = "__0_id__param")
        {
            IUdonProgram program = UdonEditorManager.Instance.Assemble(source);
            foreach (string name in program.SymbolTable.GetSymbols())
            {
                uint address = program.SymbolTable.GetAddressFromSymbol(name);
                if (name.StartsWith("__const_SystemString", StringComparison.Ordinal)) program.Heap.SetHeapVariable(address, text);
                if (name.StartsWith("__const_SystemInt32", StringComparison.Ordinal)) program.Heap.SetHeapVariable(address, number);
                if (name.StartsWith("__gintnl", StringComparison.Ordinal)) program.Heap.SetHeapVariable(address, back);
            }
            using (MemoryStream packed = new MemoryStream())
            {
                using (GZipStream zip = new GZipStream(packed, CompressionMode.Compress))
                {
                    byte[] plain = SerializationUtility.SerializeValue(program, DataFormat.Binary);
                    zip.Write(plain, 0, plain.Length);
                }
                return "MonoBehaviour:\n  m_Name: one\n  serializedProgramCompressedBytes: " + BitConverter.ToString(packed.ToArray()).Replace("-", "").ToLowerInvariant()
                    + "\n  networkCallingEntrypointMetadata:\n    - _name: " + metadata + "\n";
            }
        }

        private static string Committed()
        {
            return Asset(Data + Code, "__0_text__param", 0x38);
        }

        [Test]
        public void AProgramThatIsOnlyNumberedAndOrderedDifferentlyIsTheSame()
        {
            string moved = Asset(MovedData + MovedCode, "__3_text__param", 0x58, 5, "__2_id__param");
            Assert.AreNotEqual(Committed(), moved);
            Assert.IsNull(AsoProgramCheck.Difference(Committed(), moved));
        }

        [Test]
        public void AStaleProgramIsFound()
        {
            void Differs(string what, string after) => Assert.IsNotNull(AsoProgramCheck.Difference(Committed(), after), what);
            Assert.IsNull(AsoProgramCheck.Difference(Committed(), Committed()));
            Differs("another number", Asset(Data + Code, "__0_text__param", 0x38, 6));
            Differs("another text", Asset(Data + Code, "__0_title__param", 0x38));
            Differs("another way back", Asset(Data + Code, "__0_text__param", 0x40));
            Differs("another field", Asset(Data + Code.Replace("PUSH, speed", "PUSH, other"), "__0_text__param", 0x38));
            Differs("another instruction", Asset(Data + Code.Replace("PUSH, speed\nPOP\n", "").Replace("PUSH, speed\r\nPOP\r\n", ""), "__0_text__param", 0x38));
            Differs("another place", Asset(Data + Code.Replace("0x00000040", "0x0000004C"), "__0_text__param", 0x38));
            Differs("an argument that goes elsewhere", Asset(Data + Code.Replace("PUSH, __0__intnlparam", "PUSH, other"), "__0_text__param", 0x38));
            Differs("another event", Asset(Data + Code.Replace("Method", "Renamed"), "__0_text__param", 0x38));
            Differs("no longer an event", Asset(Data + Code.Replace(".export Method", ""), "__0_text__param", 0x38));
            Differs("no longer public", Asset(Data.Replace(".export speed", "") + Code, "__0_text__param", 0x38));
            Differs("no longer synced", Asset(Data.Replace(".sync speed, none", "") + Code, "__0_text__param", 0x38));
            Differs("another type", Asset(Data.Replace("other: %SystemSingle", "other: %SystemInt32") + Code, "__0_text__param", 0x38));
            Differs("another networked parameter", Asset(Data + Code, "__0_text__param", 0x38, 5, "__0_key__param"));
        }

        private static string Fields(params string[] fields)
        {
            string text = "MonoBehaviour:\n  serializationData:\n    SerializationNodes:\n";
            void Line(string name, int entry, string data) => text += "    - Name: " + name + "\n      Entry: " + entry + "\n      Data: " + data + "\n";
            Line("fieldDefinitions", 7, "0|Dictionary");
            Line("", 12, fields.Length.ToString());
            int id = 1;
            string first = null;
            foreach (string field in fields)
            {
                string[] parts = field.Split(' ');
                Line("", 7, "");
                Line("$k", 1, parts[0]);
                Line("$v", 7, id++ + "|UdonSharp.Compiler.FieldDefinition,\n        UdonSharp.Editor");
                // The serializer writes a type once; later fields refer to it by its id.
                if (first != null && first.EndsWith(" " + parts[1])) Line("type", 9, first.Split(' ')[0]);
                else
                {
                    first = id + " " + parts[1];
                    Line("type", 7, id++ + "|System.RuntimeType");
                    Line("", 1, parts[1]);
                    Line("", 8, "");
                }
                Line("", 8, "");
                Line("", 8, "");
            }
            Line("", 13, "");
            Line("", 8, "");
            return text;
        }

        [Test]
        public void TheFieldsOfAProgramAssetHaveNoOrder()
        {
            Assert.IsNull(AsoProgramCheck.Difference(Fields("a Int", "b Int", "c Bool"), Fields("c Bool", "b Int", "a Int")));
            Assert.IsNotNull(AsoProgramCheck.Difference(Fields("a Int", "b Int"), Fields("a Int", "b Bool")));
            Assert.IsNotNull(AsoProgramCheck.Difference(Fields("a Int", "b Int"), Fields("a Int", "c Int")));
            Assert.IsNotNull(AsoProgramCheck.Difference(Fields("a Int", "b Int"), Fields("a Int")));
            Assert.IsNotNull(AsoProgramCheck.Difference(Fields("a Int"), Fields("a Int").Replace("MonoBehaviour", "Other")));
        }
    }
}
