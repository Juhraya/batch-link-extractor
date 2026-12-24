using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BatchLinkExtractor
{
    public static class LinkExtractor
    {
        static readonly Regex Pattern = new Regex(
            @"ed2k://\|file\|[^|\r\n]+\|[0-9]+\|[0-9a-f]{32}\|(?:[^|\r\n]+?\|)*?/",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(3));

        public static List<string> Extract(string text)
        {
            var links = new List<string>();
            foreach (Match match in Pattern.Matches(text)) links.Add(match.Value);
            return links;
        }

        public static string Decode(byte[] bytes)
        {
            if (bytes.Length >= 4 && bytes[0] == 0xff && bytes[1] == 0xfe && bytes[2] == 0 && bytes[3] == 0)
                return new UTF32Encoding(false, true, true).GetString(bytes, 4, bytes.Length - 4);
            if (bytes.Length >= 4 && bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0xfe && bytes[3] == 0xff)
                return new UTF32Encoding(true, true, true).GetString(bytes, 4, bytes.Length - 4);
            if (bytes.Length >= 2 && bytes[0] == 0xff && bytes[1] == 0xfe)
                return new UnicodeEncoding(false, true, true).GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xfe && bytes[1] == 0xff)
                return new UnicodeEncoding(true, true, true).GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf)
                return new UTF8Encoding(false, true).GetString(bytes, 3, bytes.Length - 3);
            // A UTF-16 TXT without a BOM still has zero bytes in its ASCII URI characters.
            if (bytes.Length >= 8 && bytes.Length % 2 == 0)
            {
                int evenZeros = 0, oddZeros = 0, length = Math.Min(bytes.Length, 8192);
                for (int i = 0; i < length; i++)
                    if (bytes[i] == 0) { if (i % 2 == 0) evenZeros++; else oddZeros++; }
                if (oddZeros > length / 8 && oddZeros > evenZeros * 3)
                    return new UnicodeEncoding(false, false, true).GetString(bytes);
                if (evenZeros > length / 8 && evenZeros > oddZeros * 3)
                    return new UnicodeEncoding(true, false, true).GetString(bytes);
            }
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { }
            // ASCII and %-escaped ED2K links are identical in both legacy Chinese encodings.
            // For literal Chinese file names, prefer the codec that recognizes more Chinese prose.
            string gb = LegacyDecode(bytes, 54936), big5 = LegacyDecode(bytes, 950);
            if (gb == null && big5 == null) throw new InvalidDataException("TXT 编码无法识别，请转换为 UTF-8 后重试。");
            if (gb == null) return big5;
            if (big5 == null) return gb;
            return ChineseScore(big5) > ChineseScore(gb) ? big5 : gb;
        }

        static string LegacyDecode(byte[] bytes, int codePage)
        {
            try { return Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetString(bytes); }
            catch (DecoderFallbackException) { return null; }
        }

        static int ChineseScore(string value)
        {
            const string common = "的了一是我不在人有這个这中來来上大為为和國国地到以說说時时要就出會会可也你對对生能而子那得於于著着下自之年過过發发後后作里用道行所然家種种事成方多經经麼么去法學学如都同現现當当沒没動动面起看定天分還还進进好小部其些主樣样理心她本前開开但因只從从想實实日軍军者意無无力它與与長长把機机十民第公此已工使情明性知全三又關关點点正業业外將将兩两高間间由問问很最重並并物手應应戰战向頭头文體体政美相見见被利什二等產产或新己制身果加西斯月話话合回特代內内信表化老給给世位次度門门任常先海通教兒儿原東东聲声提立及比員员解壓压密碼码鏈链接離离線线下下載载視视頻频址檔档案測测试試中文";
            int score = 0;
            foreach (char c in value) if (common.IndexOf(c) >= 0) score++;
            return score;
        }
    }

    public sealed class ArchiveResult
    {
        public string Path;
        public int TextFiles;
        public readonly List<string> Links = new List<string>();
        public readonly List<string> Errors = new List<string>();
        public bool Success { get { return Links.Count > 0 && Errors.Count == 0; } }
        public string Message
        {
            get { return Success ? "成功 · " + TextFiles + " 个 TXT / " + Links.Count + " 条链接" : string.Join("；", Errors); }
        }
    }

    public sealed class BatchResult
    {
        public readonly List<ArchiveResult> Archives = new List<ArchiveResult>();
        public readonly List<string> Links = new List<string>();
        readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        public int DuplicateCount;
        public int SuccessCount { get { int count = 0; foreach (var item in Archives) if (item.Success) count++; return count; } }
        public int FailureCount { get { return Archives.Count - SuccessCount; } }
        public string LinkText { get { return string.Join(Environment.NewLine, Links); } }
        public string Summary
        {
            get { return "本次读取压缩文件 " + Archives.Count + " 个，成功 " + SuccessCount + " 个，提取 ed2k 链接 " + Links.Count + " 条，失败 " + FailureCount + " 个。" +
                (DuplicateCount > 0 ? " 已去重 " + DuplicateCount + " 条。" : ""); }
        }
        public string FailureText
        {
            get
            {
                var failures = new List<string>();
                foreach (var item in Archives)
                    if (!item.Success) failures.Add(System.IO.Path.GetFileName(item.Path) + " — " + item.Message + Environment.NewLine + "  " + item.Path);
                return string.Join(Environment.NewLine + Environment.NewLine, failures);
            }
        }
        public void Add(ArchiveResult result, bool deduplicate)
        {
            Archives.Add(result);
            foreach (string link in result.Links)
            {
                if (deduplicate && !seen.Add(link)) { DuplicateCount++; continue; }
                Links.Add(link);
            }
        }
    }

    public sealed class ArchiveReader
    {
        public const int MaxTextBytes = 64 * 1024 * 1024;
        const long MaxArchiveTextBytes = 128L * 1024 * 1024;
        readonly string executable;
        readonly TimeSpan timeout;
        public ArchiveReader(string executable) : this(executable, TimeSpan.FromMinutes(2)) { }
        internal ArchiveReader(string executable, TimeSpan timeout) { this.executable = executable; this.timeout = timeout; }

        public static bool IsSupported(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return ext == ".7z" || ext == ".rar" || ext == ".zip" || ext == ".zipx" || ext == ".tar" ||
                ext == ".cab" || ext == ".arj" || ext == ".lzh" || ext == ".lha" || ext == ".001";
        }

        public ArchiveResult Extract(string path, string password, CancellationToken token)
        {
            var result = new ArchiveResult { Path = path };
            try
            {
                token.ThrowIfCancellationRequested();
                if (!File.Exists(path)) throw new FileNotFoundException("压缩文件不存在或已被移动。");
                if (!File.Exists(executable)) throw new FileNotFoundException("缺少内置 7-Zip，请保留程序旁的 tools 文件夹。");
                if (password != null && (password.Length > 1024 || password.IndexOfAny(new char[] { '\r', '\n', '\0' }) >= 0))
                    throw new InvalidDataException("密码不能含换行或空字符，且长度不能超过 1024 个字符。");
                var listing = Run(new string[] { "l", "-slt", "-ba", "-sccUTF-8", "--", path }, 16 * 1024 * 1024, password, token);
                EnsureSucceeded(listing);
                var entries = ParseListing(new UTF8Encoding(false, true).GetString(listing.Output));
                if (entries.Count == 0) { result.Errors.Add("压缩包中没有 TXT 文件。"); return result; }
                long readBytes = 0;
                foreach (var entry in entries)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        if (entry.Size > MaxTextBytes || readBytes + entry.Size > MaxArchiveTextBytes)
                            throw new InvalidDataException("TXT 超过读取限制（单文件 64 MiB / 单压缩包 128 MiB）。");
                        // -so streams the chosen entry; -spd treats its name literally, including wildcard characters.
                        var data = Run(new string[] { "x", "-so", "-spd", "-y", "-bd", "-bb0", "-bso0", "-sccUTF-8", "--", path, entry.Path },
                            (int)Math.Min(MaxTextBytes, MaxArchiveTextBytes - readBytes), password, token);
                        EnsureSucceeded(data);
                        readBytes += data.Output.Length;
                        if (data.Output.LongLength != entry.Size) throw new InvalidDataException("TXT 读取不完整或文件名存在歧义。");
                        result.TextFiles++;
                        result.Links.AddRange(LinkExtractor.Extract(LinkExtractor.Decode(data.Output)));
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { result.Errors.Add(entry.Path + "：" + ex.Message); }
                }
                if (result.Links.Count == 0 && result.Errors.Count == 0) result.Errors.Add("已读取 " + result.TextFiles + " 个 TXT，未找到有效 ed2k 链接。");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { result.Errors.Add(ex.Message); }
            return result;
        }

        internal sealed class Entry { public string Path; public long Size; }
        internal static List<Entry> ParseListing(string text)
        {
            var entries = new List<Entry>();
            string path = null; long size = -1; bool folder = false;
            foreach (string line in (text + "\n\n").Replace("\r\n", "\n").Split('\n'))
            {
                if (line.Length == 0)
                {
                    if (path != null && !folder && path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    {
                        if (size < 0) throw new InvalidDataException("无法识别 TXT 大小：" + path);
                        entries.Add(new Entry { Path = path, Size = size });
                    }
                    path = null; size = -1; folder = false;
                }
                else if (line.StartsWith("Path = ", StringComparison.Ordinal)) path = line.Substring(7);
                else if (line.StartsWith("Size = ", StringComparison.Ordinal))
                { if (!long.TryParse(line.Substring(7), out size)) size = -1; }
                else if (line == "Folder = +" || line.StartsWith("Attributes = D", StringComparison.Ordinal)) folder = true;
            }
            return entries;
        }

        sealed class CommandResult { public int ExitCode; public byte[] Output; public string Error; }
        static void EnsureSucceeded(CommandResult result)
        {
            if (result.ExitCode == 0) return;
            string error = result.Error;
            if (error.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("encrypted", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidDataException("需要密码或密码错误，请填写正确的压缩包密码后重试。");
            if (error.IndexOf("Missing volume", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("Unexpected end", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidDataException("压缩包不完整或分卷缺失，请将所有分卷放在同一文件夹并添加首卷。");
            if (error.IndexOf("Can not open", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("Cannot open", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidDataException("无法打开压缩包，文件可能损坏、格式不受支持或需要密码。");
            string detail = error.Trim().Replace("\r\n", " ").Replace('\n', ' ');
            if (detail.Length > 250) detail = detail.Substring(0, 250) + "…";
            throw new InvalidDataException("7-Zip 读取失败（代码 " + result.ExitCode + "）。" + detail);
        }

        CommandResult Run(string[] arguments, int maxBytes, string password, CancellationToken token)
        {
            var quoted = new List<string>();
            foreach (var argument in arguments) quoted.Add(QuoteArgument(argument));
            var info = new ProcessStartInfo(executable, string.Join(" ", quoted))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                RedirectStandardError = true, RedirectStandardInput = true, StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = System.IO.Path.GetDirectoryName(executable)
            };
            using (var process = new Process { StartInfo = info })
            {
                if (!process.Start()) throw new IOException("无法启动内置 7-Zip。");
                Task<byte[]> stdout = Task.Run(() => ReadBounded(process.StandardOutput.BaseStream, maxBytes));
                Task<byte[]> stderr = Task.Run(() => ReadBounded(process.StandardError.BaseStream, 1024 * 1024));
                var watch = Stopwatch.StartNew();
                try
                {
                    // 7-Zip uses its own Windows argument parser, which cannot represent a literal quote.
                    // Feed the UTF-8 password to its prompt instead; password never enters the command line.
                    if (!string.IsNullOrEmpty(password))
                    {
                        byte[] input = Encoding.UTF8.GetBytes(password + "\n");
                        try { process.StandardInput.BaseStream.Write(input, 0, input.Length); process.StandardInput.BaseStream.Flush(); }
                        catch (IOException) { if (!process.HasExited) throw; }
                        finally { Array.Clear(input, 0, input.Length); }
                    }
                    process.StandardInput.Close();
                    while (!process.WaitForExit(80))
                    {
                        token.ThrowIfCancellationRequested();
                        if (stdout.IsFaulted) stdout.GetAwaiter().GetResult();
                        if (stderr.IsFaulted) stderr.GetAwaiter().GetResult();
                        if (watch.Elapsed > timeout) throw new IOException("读取超时，请检查压缩包，或分批提取后重试。");
                    }
                    token.ThrowIfCancellationRequested();
                    return new CommandResult { ExitCode = process.ExitCode, Output = stdout.GetAwaiter().GetResult(), Error = Encoding.UTF8.GetString(stderr.GetAwaiter().GetResult()) };
                }
                finally
                {
                    if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
                    // Observe both tasks after closing the child, including the cancellation/limit paths.
                    try { Task.WaitAll(stdout, stderr); } catch (AggregateException) { }
                }
            }
        }

        static byte[] ReadBounded(Stream stream, int maxBytes)
        {
            using (var output = new MemoryStream())
            {
                byte[] buffer = new byte[8192]; int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + read > maxBytes) throw new InvalidDataException("读取内容超过限制，请缩小 TXT 文件后重试。");
                    output.Write(buffer, 0, read);
                }
                return output.ToArray();
            }
        }

        internal static string QuoteArgument(string value)
        {
            // 7-Zip's SplitCommandLine toggles quotes and preserves every backslash verbatim.
            // Windows file paths cannot contain a quote; unusual archive entry names fail explicitly.
            if (value.IndexOf('"') >= 0) throw new InvalidDataException("TXT 内部文件名包含双引号，无法直接读取，请改名后重试。");
            return "\"" + value + "\"";
        }
    }
}
