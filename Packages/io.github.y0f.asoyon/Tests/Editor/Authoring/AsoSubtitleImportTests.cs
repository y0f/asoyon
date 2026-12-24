using System.IO;
using System.Text;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Asoyon.Tests
{
    public class AsoSubtitleImportTests
    {
        [TestCase(AsoTextEncoding.Utf8, "\u3053\u3093\u306b\u3061\u306f")]
        [TestCase(AsoTextEncoding.ShiftJis, "\u3053\u3093\u306b\u3061\u306f")]
        [TestCase(AsoTextEncoding.EucJp, "\u3053\u3093\u306b\u3061\u306f")]
        [TestCase(AsoTextEncoding.Gbk, "\u4f60\u597d\u4e16\u754c")]
        [TestCase(AsoTextEncoding.Big5, "\u4f60\u597d\u4e16\u754c")]
        [TestCase(AsoTextEncoding.EucKr, "\uc548\ub155\ud558\uc138\uc694")]
        [TestCase(AsoTextEncoding.Windows1250, "\u017dlu\u0165ou\u010dk\u00fd")]
        [TestCase(AsoTextEncoding.Windows1251, "\u041f\u0440\u0438\u0432\u0435\u0442")]
        [TestCase(AsoTextEncoding.Windows1252, "Sch\u00f6n \u2013 d\u00e9j\u00e0")]
        public void EveryEncodingIsRead(AsoTextEncoding choice, string text)
        {
            byte[] bytes = Encoding.GetEncoding(AsoSubtitleImport.CodePage(choice)).GetBytes(text);
            Assert.AreEqual(text, AsoSubtitleImport.Decode(bytes, choice, out bool sure));
            Assert.IsTrue(sure);
            AsoSubtitleImport.Decode(bytes, AsoTextEncoding.Auto, out sure);
            Assert.AreEqual(choice == AsoTextEncoding.Utf8, sure, "Auto asks when the bytes are not UTF-8");
        }

        [Test]
        public void AByteOrderMarkWinsAndIsRemoved()
        {
            foreach (Encoding encoding in new[] { new UTF8Encoding(true), Encoding.Unicode, Encoding.BigEndianUnicode })
            {
                byte[] mark = encoding.GetPreamble(), text = encoding.GetBytes("a\r\nb\rc");
                byte[] bytes = new byte[mark.Length + text.Length];
                mark.CopyTo(bytes, 0);
                text.CopyTo(bytes, mark.Length);
                Assert.AreEqual("a\nb\nc", AsoSubtitleImport.Decode(bytes, AsoTextEncoding.ShiftJis, out _), encoding.WebName);
                Assert.AreEqual("a\nb\nc", AsoSubtitleImport.Decode(bytes, AsoTextEncoding.Auto, out bool sure), encoding.WebName);
                Assert.IsTrue(sure);
            }
        }

        [TestCase("movie.ja.srt", "ja")]
        [TestCase("Some Movie_PT-br.vtt", "pt-BR")]
        [TestCase("movie.srt", "")]
        [TestCase("the.end.srt", "")]
        public void TheFileNameGivesTheLanguage(string name, string expected)
        {
            Assert.AreEqual(expected, AsoSubtitleImport.LanguageOf(name));
        }

        [Test]
        public void ThePreviewHasTheSpokenLines()
        {
            Assert.AreEqual("Hello\nthere", AsoSubtitleImport.Preview("WEBVTT\n\n1\n00:01.000 --> 00:02.000\nHello\nthere\n\n2\n00:03.000 --> 00:04.000\nmore\n", 2));
        }

        [Test]
        public void TheSameFileIsReadAgainInItsEncoding()
        {
            using (AsoPlayerScene scene = new AsoPlayerScene())
            {
                AsoPlaylist list = AsoConfigEditor.AddPlaylist(scene.Add());
                list.entries = new[] { new AsoPlaylistEntry() };
                string outside = Path.Combine(Path.GetTempPath(), "aso-again.ja.srt");
                AsoPlaylistEditor editor = (AsoPlaylistEditor)UnityEditor.Editor.CreateEditor(list);
                try
                {
                    File.WriteAllBytes(outside, Encoding.GetEncoding(932).GetBytes("\u3053"));
                    editor.AddFiles(0, new[] { outside });
                    AsoPlaylistSubtitle track = list.entries[0].subtitles[0];
                    track.encoding = AsoTextEncoding.ShiftJis;
                    string source = AssetDatabase.GetAssetPath(track.source);
                    File.WriteAllBytes(source, Encoding.GetEncoding(932).GetBytes("\u3093"));
                    editor.AddFiles(0, new[] { source });
                    Assert.AreEqual(1, list.entries[0].subtitles.Length);
                    Assert.AreEqual("\u3093", list.entries[0].subtitles[0].file.text);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(editor);
                    File.Delete(outside);
                }
            }
        }

        [Test]
        public void ADroppedFileBecomesAUtf8CopyThatCanBeConvertedAgain()
        {
            using (new AsoPlayerScene())
            {
                string path = Path.Combine(Path.GetTempPath(), "aso-import.ja.srt");
                try
                {
                    File.WriteAllBytes(path, Encoding.GetEncoding(932).GetBytes("\u3053\u3093\u306b\u3061\u306f"));
                    AsoPlaylistSubtitle track = new AsoPlaylistSubtitle();
                    AsoSubtitleImport.Import(track, path);
                    Assert.AreEqual("ja", track.lang);
                    Assert.AreNotEqual("\u3053\u3093\u306b\u3061\u306f", track.file.text);
                    string first = AssetDatabase.GetAssetPath(track.file);
                    track.encoding = AsoTextEncoding.ShiftJis;
                    AsoSubtitleImport.Convert(track);
                    Assert.AreEqual("\u3053\u3093\u306b\u3061\u306f", track.file.text);
                    Assert.AreEqual(first, AssetDatabase.GetAssetPath(track.file), "the same copy is rewritten");
                }
                finally
                {
                    File.Delete(path);
                }
            }
        }
    }
}
