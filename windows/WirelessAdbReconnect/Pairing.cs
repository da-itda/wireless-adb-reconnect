using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using static WirelessAdbReconnect.Lang;

namespace WirelessAdbReconnect
{
    // 페어링 풀림 — 휴대폰이 이 PC를 무선 디버깅의 '페어링된 기기'에서 지운 경우 (Mac 앱 Pairing.swift와 같은 내용)
    // · 휴대폰은 Wi‑Fi에 보이고 TCP 접속도 되지만 `adb connect`는 이유 없이 "failed to connect to IP:포트"로 끝난다
    // · 진짜 이유는 adb 서버 로그에만 있다: TLS 핸드셰이크에서 휴대폰이 이 PC의 인증서를 모른다고 거절 (SSLV3_ALERT_CERTIFICATE_UNKNOWN)
    // · 흔한 원인: Android는 7일 동안 다시 연결하지 않은 컴퓨터의 adb 승인을 저절로 지운다 → Reviver.KeepPaired
    // · 휴대폰 쪽 목록은 앱이 지울 수 없다(루트 권한 필요) → QR로 새로 페어링하고, 이 PC 쪽 기록만 정리한다
    static class Pairing
    {
        /// 서버 로그의 지금 크기 — 이 뒤에 쓰인 줄만 본다 (앱이 띄운 서버만 이 파일에 쓴다)
        public static long LogMark()
        {
            try { return File.Exists(Paths.ServerLog) ? new FileInfo(Paths.ServerLog).Length : 0; } catch { return 0; }
        }

        /// mark 뒤로 휴대폰이 이 PC의 인증서를 거절한 적이 있는지
        public static bool Rejected(long mark)
        {
            try
            {
                using (var f = new FileStream(Paths.ServerLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (f.Length <= mark) return false;
                    f.Seek(mark, SeekOrigin.Begin);
                    using (var r = new StreamReader(f, Encoding.UTF8)) return r.ReadToEnd().Contains("CERTIFICATE_UNKNOWN");
                }
            }
            catch { return false; }
        }

        /// `adb pair` 출력의 "[guid=adb-XXXX-yyyyyy]"
        public static string GuidInPairOutput(string output)
        {
            var m = Regex.Match(output ?? "", @"guid=([^\]\s]+)");
            return m.Success ? m.Groups[1].Value : null;
        }
    }

    /// 이 PC가 페어링한 휴대폰 기록 %USERPROFILE%\.android\adb_known_hosts.pb
    /// · 형식(adb의 known_hosts.proto): AdbKnownHosts { repeated HostInfo host_infos = 1 } / HostInfo { string guid = 1 }
    /// · adb는 페어링할 때마다 한 줄을 덧붙이기만 해서 같은 휴대폰이 여러 번 쌓인다
    /// · guid = mDNS 서비스 이름 "adb-<일련번호>-<무작위 6자>" — 휴대폰이 무선 디버깅 신원을 새로 만들면 뒤 6자가 바뀐다
    static class KnownHosts
    {
        static string File_ => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".android", "adb_known_hosts.pb");

        /// 기록된 guid들 (파일이 없으면 빈 목록, 모르는 형식이면 null — 그때는 건드리지 않는다)
        public static List<string> Read()
        {
            try { return File.Exists(File_) ? Decode(File.ReadAllBytes(File_)) : new List<string>(); }
            catch { return null; }
        }

        /// "adb-R5XX00XXXXX-Ab12Cd" → "R5XX00XXXXX" (모르는 모양이면 null)
        public static string Serial(string guid)
        {
            if (guid == null || !guid.StartsWith("adb-")) return null;
            var dash = guid.LastIndexOf('-');
            return dash > 4 ? guid.Substring(4, dash - 4) : null;
        }

        /// 페어링에 성공한 뒤: 같은 휴대폰(일련번호가 같은)의 예전 기록과 중복을 지우고 새 기록 하나만 남긴다
        public static void Replace(string guid)
        {
            var old = Read();
            if (old == null) { Log.Write(L("  페어링 기록 형식을 몰라 정리하지 않음", "  Unknown pairing record format — left as is")); return; }
            var sn = Serial(guid);
            var kept = new List<string>();
            foreach (var g in old)
                if (g != guid && (sn == null || Serial(g) != sn) && !kept.Contains(g)) kept.Add(g);
            kept.Add(guid);
            if (kept.SequenceEqual(old)) return;
            try
            {
                var tmp = File_ + ".tmp";
                File.WriteAllBytes(tmp, Encode(kept));
                if (File.Exists(File_)) File.Replace(tmp, File_, null); else File.Move(tmp, File_);
            }
            catch (Exception e)
            {
                Log.Write(L("  페어링 기록 정리 실패: ", "  Couldn't tidy pairing records: ") + e.Message);
                return;
            }
            Log.Write(L("  이 PC의 페어링 기록 정리: {0}줄 → {1}줄", "  Tidied this PC's pairing records: {0} → {1} lines", old.Count, kept.Count));
        }

        // ---------- protobuf (필드 1, 길이 구분 문자열만) ----------

        public static List<string> Decode(byte[] b)
        {
            var i = 0;
            int? Varint()
            {
                int v = 0, shift = 0;
                while (i < b.Length && shift < 35)
                {
                    var x = b[i++];
                    v |= (x & 0x7f) << shift;
                    if ((x & 0x80) == 0) return v;
                    shift += 7;
                }
                return null;
            }
            var list = new List<string>();
            while (i < b.Length)
            {
                if (Varint() != 0x0a) return null;
                var n = Varint();
                if (n == null || n < 0 || i + n > b.Length) return null;
                var end = i + n.Value;
                var guid = "";
                while (i < end)
                {
                    if (Varint() != 0x0a) return null;
                    var m = Varint();
                    if (m == null || m < 0 || i + m > end) return null;
                    guid = Encoding.UTF8.GetString(b, i, m.Value);
                    i += m.Value;
                }
                list.Add(guid);
            }
            return list;
        }

        public static byte[] Encode(IEnumerable<string> guids)
        {
            IEnumerable<byte> Varint(int v)
            {
                var o = new List<byte>();
                do { var x = (byte)(v & 0x7f); v >>= 7; if (v > 0) x |= 0x80; o.Add(x); } while (v > 0);
                return o;
            }
            var output = new List<byte>();
            foreach (var g in guids)
            {
                var s = Encoding.UTF8.GetBytes(g);
                var inner = new List<byte> { 0x0a };
                inner.AddRange(Varint(s.Length));
                inner.AddRange(s);
                output.Add(0x0a);
                output.AddRange(Varint(inner.Count));
                output.AddRange(inner);
            }
            return output.ToArray();
        }
    }
}
