using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 릴리스 zip을 확인하고 프로그램 폴더의 파일을 바꾼다. 실행 중인 exe도 이름은 바꿀 수 있으므로
    /// 기존 파일을 옆으로 옮기고 새 파일을 놓는다. 도중에 실패하면 옮긴 파일을 되돌린다.
    /// </summary>
    internal sealed class UpdatePackage
    {
        internal const string AssetName = "Poe2TradeSearch.zip";
        internal const int MaxBytes = 64 * 1024 * 1024;
        private const string ExeName = "Poe2TradeSearch.exe", DownloadRoot = "https://github.com/morecool/poe2tradesearch/releases/download/";
        // 다른 파일을 지우지 않도록 이 프로그램만 쓰는 이름을 붙인다.
        internal const string OldSuffix = ".poe2update-old", NewSuffix = ".poe2update-new";

        private readonly Dictionary<string, byte[]> mFiles = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, byte[]> mPlaced = new Dictionary<string, byte[]>(); // 새 파일을 놓은 자리와 내용
        private readonly List<string> mMoved = new List<string>();  // 기존 파일을 옮긴 자리

        private UpdatePackage() { }

        internal static bool IsTrustedUrl(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.AbsoluteUri.StartsWith(DownloadRoot, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>zip을 읽는다. digest는 GitHub가 알려 준 "sha256:…". 맞지 않거나 내용이 이상하면 InvalidDataException.</summary>
        internal static UpdatePackage Read(byte[] zip, string digest)
        {
            string actual;
            using (SHA256 sha = SHA256.Create()) actual = "sha256:" + BitConverter.ToString(sha.ComputeHash(zip)).Replace("-", "");
            if (!string.Equals(actual, digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("받은 파일의 체크섬이 다릅니다");

            UpdatePackage package = new UpdatePackage();
            int total = 0;
            using (ZipArchive archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/")) continue;
                    if (name.Split('/').Any(p => p.Trim(' ', '.') == "" || p.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) >= 0))
                        throw new InvalidDataException("압축 파일에 잘못된 경로가 있습니다: " + name);

                    using (Stream stream = entry.Open())
                    using (MemoryStream content = new MemoryStream())
                    {
                        byte[] buffer = new byte[81920];
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if ((total += read) > MaxBytes) throw new InvalidDataException("압축 파일이 너무 큽니다");
                            content.Write(buffer, 0, read);
                        }
                        package.mFiles[name] = content.ToArray();
                    }
                }
            if (!package.mFiles.ContainsKey(ExeName)) throw new InvalidDataException("압축 파일에 프로그램이 없습니다");
            return package;
        }

        /// <summary>
        /// 파일을 바꾼다. exeName은 지금 실행 파일의 이름(사용자가 바꿨을 수 있다).
        /// verifyExe는 기존 파일을 건드리기 전에 새 exe의 경로를 받아 확인한다. 실패하면 모두 되돌리고 예외를 던진다.
        /// </summary>
        internal void Install(string folder, string exeName, Action<string> verifyExe)
        {
            Dictionary<string, byte[]> targets = mFiles.ToDictionary(f => Path.Combine(folder, TargetName(f.Key, exeName)), f => f.Value);
            try
            {
                foreach (KeyValuePair<string, byte[]> target in targets)
                {
                    // 관리자 권한으로 쓰므로 다른 곳을 가리키는 링크를 따라가지 않는다.
                    string directory = Path.GetDirectoryName(target.Key);
                    for (string d = directory; d.Length > folder.TrimEnd('\\', '/').Length; d = Path.GetDirectoryName(d))
                        if (IsLink(d)) throw new InvalidDataException("프로그램 폴더에 다른 곳을 가리키는 폴더가 있습니다: " + d);
                    Directory.CreateDirectory(directory);
                    File.Delete(target.Key + NewSuffix); // 링크였으면 링크만 지워진다
                    using (FileStream file = new FileStream(target.Key + NewSuffix, FileMode.CreateNew, FileAccess.Write))
                    {
                        file.Write(target.Value, 0, target.Value.Length);
                        file.Flush(true);
                    }
                }
                verifyExe(Path.Combine(folder, exeName) + NewSuffix);

                foreach (string path in targets.Keys)
                {
                    File.Delete(path + OldSuffix);
                    if (File.Exists(path))
                    {
                        File.Move(path, path + OldSuffix);
                        mMoved.Add(path);
                    }
                    File.Move(path + NewSuffix, path);
                    mPlaced.Add(path, targets[path]);
                }
            }
            catch
            {
                Rollback();
                foreach (string path in targets.Keys) TryDelete(path + NewSuffix);
                throw;
            }
        }

        /// <summary>
        /// 놓은 파일을 바꾸지 못하게 잠그고 받은 내용 그대로인지 확인한다. 새 프로그램은 관리자 권한을 이어받으므로
        /// 실행이 끝날 때까지 잠가 둔다. 내용이 다르면 InvalidDataException.
        /// </summary>
        internal IDisposable LockPlaced()
        {
            FileLocks locks = new FileLocks();
            try
            {
                foreach (KeyValuePair<string, byte[]> file in mPlaced)
                {
                    FileStream stream = new FileStream(file.Key, FileMode.Open, FileAccess.Read, FileShare.Read);
                    locks.Streams.Add(stream);
                    using (MemoryStream content = new MemoryStream())
                    {
                        stream.CopyTo(content);
                        if (!content.ToArray().SequenceEqual(file.Value)) throw new InvalidDataException("설치한 파일이 도중에 바뀌었습니다");
                    }
                }
                return locks;
            }
            catch
            {
                locks.Dispose();
                throw;
            }
        }

        private sealed class FileLocks : IDisposable
        {
            internal readonly List<FileStream> Streams = new List<FileStream>();
            public void Dispose() { foreach (FileStream stream in Streams) stream.Dispose(); }
        }

        /// <summary>바꾼 파일을 되돌린다. 하나가 실패해도 나머지는 계속 되돌린다.</summary>
        internal void Rollback()
        {
            foreach (string path in mPlaced.Keys) TryDelete(path);
            foreach (string path in mMoved)
                try { if (!File.Exists(path)) File.Move(path + OldSuffix, path); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            mPlaced.Clear();
            mMoved.Clear();
        }

        private static string TargetName(string name, string exeName)
        {
            if (name.Equals(ExeName, StringComparison.OrdinalIgnoreCase)) return exeName;
            if (name.Equals(ExeName + ".config", StringComparison.OrdinalIgnoreCase)) return exeName + ".config";
            return name.Replace('/', Path.DirectorySeparatorChar);
        }

        /// <summary>지난 업데이트가 남긴 파일을 지운다. 모두 지웠으면 true.</summary>
        internal static bool CleanUp(string folder)
        {
            string data = Path.Combine(folder, "data");
            List<string> files = Directory.GetFiles(folder, "*.poe2update-*").ToList();
            foreach (string directory in new[] { data, Path.Combine(data, "default") })
            {
                if (!Directory.Exists(directory) || IsLink(directory)) break;
                files.AddRange(Directory.GetFiles(directory, "*.poe2update-*"));
            }
            return files.Count(f => !TryDelete(f)) == 0;
        }

        private static bool IsLink(string directory)
        {
            DirectoryInfo info = new DirectoryInfo(directory);
            return info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0;
        }

        private static bool TryDelete(string path)
        {
            try { File.Delete(path); return true; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
        }
    }
}
