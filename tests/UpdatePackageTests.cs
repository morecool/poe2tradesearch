using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public sealed class UpdatePackageTests : IDisposable
    {
        private readonly string mFolder = Path.Combine(Path.GetTempPath(), "update-test-" + Guid.NewGuid());

        public UpdatePackageTests()
        {
            Write("Poe2TradeSearch.exe", "old exe");
            Write("data/Parser.txt", "old parser");
            Write("data/FiltersKO.txt", "받아 둔 목록");
            Write("내 파일.old", "그대로");
        }

        public void Dispose() { Directory.Delete(mFolder, true); }

        private void Write(string name, string text)
        {
            string path = Path.Combine(mFolder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        private Dictionary<string, string> Files()
        {
            return Directory.GetFiles(mFolder, "*", SearchOption.AllDirectories).ToDictionary(f => f.Substring(mFolder.Length + 1).Replace('\\', '/'), File.ReadAllText);
        }

        private static byte[] Zip(params string[] names)
        {
            MemoryStream stream = new MemoryStream();
            using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
                foreach (string name in names)
                    using (StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open())) writer.Write("new " + name);
            return stream.ToArray();
        }

        private static string Digest(byte[] data)
        {
            using (SHA256 sha = SHA256.Create()) return "sha256:" + BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        private static UpdatePackage Read(params string[] names) { byte[] zip = Zip(names); return UpdatePackage.Read(zip, Digest(zip)); }

        private static readonly string[] sNames = { "Poe2TradeSearch.exe", "Poe2TradeSearch.exe.config", "data/Parser.txt", "data/default/ItemsKO.txt" };

        [Fact]
        public void 파일을_바꾸고_나머지는_그대로_둔다()
        {
            string verified = null;
            Read(sNames).Install(mFolder, "Poe2TradeSearch.exe", path => verified = File.ReadAllText(path));
            Assert.Equal("new Poe2TradeSearch.exe", verified);

            Assert.True(UpdatePackage.CleanUp(mFolder));
            Dictionary<string, string> files = Files();
            Assert.Equal(6, files.Count);
            foreach (string name in sNames) Assert.Equal("new " + name, files[name]);
            Assert.Equal("받아 둔 목록", files["data/FiltersKO.txt"]);
            Assert.Equal("그대로", files["내 파일.old"]);
        }

        [Fact]
        public void 이름을_바꾼_실행_파일도_그_자리에서_바꾼다()
        {
            File.Move(Path.Combine(mFolder, "Poe2TradeSearch.exe"), Path.Combine(mFolder, "시세.exe"));
            Read(sNames).Install(mFolder, "시세.exe", path => { });
            Dictionary<string, string> files = Files();
            Assert.Equal("new Poe2TradeSearch.exe", files["시세.exe"]);
            Assert.Equal("new Poe2TradeSearch.exe.config", files["시세.exe.config"]);
            Assert.False(files.ContainsKey("Poe2TradeSearch.exe"));
        }

        [Fact]
        public void 확인에_실패하면_아무것도_바꾸지_않는다()
        {
            Dictionary<string, string> before = Files();
            Assert.Throws<InvalidDataException>(() => Read(sNames).Install(mFolder, "Poe2TradeSearch.exe", path => { throw new InvalidDataException(); }));
            Assert.Equal(before, Files());
        }

        [Fact]
        public void 도중에_실패하면_바꾼_파일을_되돌린다()
        {
            Directory.CreateDirectory(Path.Combine(mFolder, "data/default/ItemsKO.txt")); // 파일을 놓을 수 없는 자리
            Dictionary<string, string> before = Files();
            Assert.ThrowsAny<IOException>(() => Read(sNames).Install(mFolder, "Poe2TradeSearch.exe", path => { }));
            Assert.Equal(before, Files());
        }

        [Fact]
        public void 새_버전이_실행되지_않으면_되돌린다()
        {
            Dictionary<string, string> before = Files();
            UpdatePackage package = Read(sNames);
            package.Install(mFolder, "Poe2TradeSearch.exe", path => { });
            package.Rollback();
            Assert.Equal(before, Files());
        }

        [Fact]
        public void 설치한_뒤_파일이_바뀌면_실행하지_않는다()
        {
            UpdatePackage package = Read(sNames);
            package.Install(mFolder, "Poe2TradeSearch.exe", path => { });
            using (package.LockPlaced())
                Assert.ThrowsAny<IOException>(() => new FileStream(Path.Combine(mFolder, "Poe2TradeSearch.exe"), FileMode.Open, FileAccess.Write, FileShare.None).Dispose());

            Write("Poe2TradeSearch.exe", "바꿔치기");
            Assert.Throws<InvalidDataException>(() => package.LockPlaced());
            package.Rollback(); // 잠금이 남아 있지 않아 되돌릴 수 있다
            Assert.Equal("old exe", Files()["Poe2TradeSearch.exe"]);
        }

        [Fact]
        public void 링크로_된_폴더를_따라가지_않는다()
        {
            string outside = mFolder + "-outside", data = Path.Combine(mFolder, "data");
            Directory.Delete(data, true);
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "a.poe2update-old"), "남의 파일");
            try
            {
                try { Directory.CreateSymbolicLink(data, outside); }
                catch (IOException) { return; } // 링크를 만들 권한이 없는 PC
                Assert.Throws<InvalidDataException>(() => Read(sNames).Install(mFolder, "Poe2TradeSearch.exe", path => { }));
                Assert.True(UpdatePackage.CleanUp(mFolder));
                Assert.Equal(new[] { "a.poe2update-old" }, Directory.GetFiles(outside).Select(Path.GetFileName));
                Assert.Equal("old exe", File.ReadAllText(Path.Combine(mFolder, "Poe2TradeSearch.exe")));
                Directory.Delete(data);
            }
            finally { Directory.Delete(outside, true); }
        }

        [Fact]
        public void 체크섬이_다르면_거절한다()
        {
            byte[] zip = Zip(sNames);
            string digest = Digest(zip);
            zip[zip.Length / 2] ^= 1;
            foreach (string bad in new[] { digest, null, "", "sha256:" }) Assert.Throws<InvalidDataException>(() => UpdatePackage.Read(zip, bad));
        }

        [Theory]
        [InlineData("../evil.exe")]
        [InlineData("data/../../evil.exe")]
        [InlineData("..\\evil.exe")]
        [InlineData("/evil.exe")]
        [InlineData("C:/evil.exe")]
        [InlineData("data/a.txt:stream")]
        public void 폴더_밖에_쓰는_압축_파일은_거절한다(string name) { Assert.Throws<InvalidDataException>(() => Read("Poe2TradeSearch.exe", name)); }

        [Fact]
        public void 프로그램이_없는_압축_파일은_거절한다() { Assert.Throws<InvalidDataException>(() => Read("data/Parser.txt")); }

        [Theory]
        [InlineData("https://github.com/morecool/poe2tradesearch/releases/download/v0.5.23.10/Poe2TradeSearch.zip", true)]
        [InlineData("http://github.com/morecool/poe2tradesearch/releases/download/v1/Poe2TradeSearch.zip", false)]
        [InlineData("https://github.com/morecool/poe2tradesearch/releases/download/../../../../other/repo/a.zip", false)]
        [InlineData("https://github.com.example.com/morecool/poe2tradesearch/releases/download/a.zip", false)]
        [InlineData(null, false)]
        public void 이_포크의_릴리스에서만_받는다(string url, bool expected) { Assert.Equal(expected, UpdatePackage.IsTrustedUrl(url)); }
    }
}
