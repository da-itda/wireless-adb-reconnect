// 페어링 풀림 — 휴대폰이 이 Mac을 무선 디버깅의 '페어링된 기기'에서 지운 경우 (2026-12-08 실제로 겪음)
// · 휴대폰은 Wi‑Fi에 보이고 TCP 접속도 되지만 `adb connect`는 이유 없이 "failed to connect to IP:포트"로 끝난다
// · 진짜 이유는 adb 서버 로그에만 있다: TLS 핸드셰이크에서 휴대폰이 이 Mac의 인증서를 모른다고 거절
//   (tls_connection.cpp … SSL_peek failed [SSLV3_ALERT_CERTIFICATE_UNKNOWN])
// · 흔한 원인: Android는 7일 동안 다시 연결하지 않은 컴퓨터의 adb 승인을 저절로 지운다
//   (개발자 옵션 'Disable adb authorization timeout'을 켜면 지우지 않음)
// · 휴대폰 쪽 목록은 앱이 지울 수 없다(루트 권한 필요) → QR로 새로 페어링하고, 이 Mac 쪽 기록만 정리한다
import Foundation

enum Pairing {
    /// 서버 로그의 지금 크기 — 이 뒤에 쓰인 줄만 본다 (앱이 띄운 서버만 이 파일에 쓴다)
    static func logMark() -> UInt64 {
        ((try? FileManager.default.attributesOfItem(atPath: serverLogURL.path)[.size]) as? NSNumber)?.uint64Value ?? 0
    }

    /// mark 뒤로 휴대폰이 이 Mac의 인증서를 거절한 적이 있는지
    static func rejected(since mark: UInt64) -> Bool {
        guard let h = try? FileHandle(forReadingFrom: serverLogURL) else { return false }
        defer { try? h.close() }
        let size = (try? h.seekToEnd()) ?? 0
        guard size > mark else { return false }
        try? h.seek(toOffset: mark)
        let text = String(decoding: h.readDataToEndOfFile(), as: UTF8.self)
        return text.contains("CERTIFICATE_UNKNOWN")
    }

    /// `adb pair` 출력의 "[guid=adb-XXXX-yyyyyy]"
    static func guid(inPairOutput out: String) -> String? {
        guard let r = out.range(of: #"guid=([^\]\s]+)"#, options: .regularExpression) else { return nil }
        return String(out[r].dropFirst(5))
    }
}

/// 이 Mac이 페어링한 휴대폰 기록 ~/.android/adb_known_hosts.pb
/// · 형식(adb의 known_hosts.proto): AdbKnownHosts { repeated HostInfo host_infos = 1 } / HostInfo { string guid = 1 }
/// · adb는 페어링할 때마다 한 줄을 덧붙이기만 해서 같은 휴대폰이 여러 번 쌓인다 (이 Mac에서 14줄 중 같은 폰 9줄)
/// · guid는 mDNS 서비스 이름과 같다: "adb-<일련번호>-<무작위 6자>" — 휴대폰이 무선 디버깅 신원을 새로 만들면 뒤 6자가 바뀐다
enum KnownHosts {
    static let url = home.appendingPathComponent(".android/adb_known_hosts.pb")

    /// 기록된 guid들 (파일이 없으면 [], 모르는 형식이면 nil — 그때는 건드리지 않는다)
    static func read() -> [String]? {
        guard let data = try? Data(contentsOf: url) else { return FileManager.default.fileExists(atPath: url.path) ? nil : [] }
        return decode([UInt8](data))
    }

    /// 휴대폰(mDNS 이름 = guid)이 이 Mac의 기록에 있는지 (기록을 읽을 수 없으면 nil)
    static func contains(_ guid: String) -> Bool? { read().map { $0.contains(guid) } }

    /// "adb-R5XX00XXXXX-Ab12Cd" → "R5XX00XXXXX" (모르는 모양이면 nil)
    static func serial(of guid: String) -> String? {
        guard guid.hasPrefix("adb-"), let dash = guid.lastIndex(of: "-") else { return nil }
        let s = guid[guid.index(guid.startIndex, offsetBy: 4)..<dash]
        return s.isEmpty ? nil : String(s)
    }

    /// 페어링에 성공한 뒤: 같은 휴대폰(일련번호가 같은)의 예전 기록과 중복을 지우고 새 기록 하나만 남긴다.
    /// 다른 휴대폰 기록은 순서를 지켜 한 줄씩만 남긴다. 바꾼 줄 수를 돌려준다 (못 바꾸면 nil)
    @discardableResult
    static func replace(with guid: String) -> Int? {
        guard let old = read() else { log(L("  페어링 기록 형식을 몰라 정리하지 않음", "  Unknown pairing record format — left as is")); return nil }
        let sn = serial(of: guid)
        var kept: [String] = []
        for g in old where g != guid && (sn == nil || serial(of: g) != sn) && !kept.contains(g) { kept.append(g) }
        kept.append(guid)
        guard kept != old else { return 0 }
        do {
            try Data(encode(kept)).write(to: url, options: .atomic)
            try? FileManager.default.setAttributes([.posixPermissions: 0o640], ofItemAtPath: url.path)
        } catch {
            log(L("  페어링 기록 정리 실패: ", "  Couldn't tidy pairing records: ") + "\(error)")
            return nil
        }
        log(L("  이 Mac의 페어링 기록 정리: {0}줄 → {1}줄", "  Tidied this Mac's pairing records: {0} → {1} lines", old.count, kept.count))
        return old.count - kept.count
    }

    // MARK: protobuf (필드 1, 길이 구분 문자열만)

    static func decode(_ b: [UInt8]) -> [String]? {
        var i = 0
        func varint() -> Int? {
            var v = 0, shift = 0
            while i < b.count, shift < 35 {
                let x = b[i]; i += 1
                v |= Int(x & 0x7f) << shift
                if x & 0x80 == 0 { return v }
                shift += 7
            }
            return nil
        }
        var out: [String] = []
        while i < b.count {
            guard varint() == 0x0a, let n = varint(), n >= 0, i + n <= b.count else { return nil }
            let end = i + n
            var guid = ""
            while i < end {
                guard varint() == 0x0a, let m = varint(), m >= 0, i + m <= end,
                      let s = String(bytes: b[i..<(i + m)], encoding: .utf8) else { return nil }
                guid = s; i += m
            }
            out.append(guid)
        }
        return out
    }

    static func encode(_ guids: [String]) -> [UInt8] {
        func varint(_ v: Int) -> [UInt8] {
            var v = v, out: [UInt8] = []
            repeat { var x = UInt8(v & 0x7f); v >>= 7; if v > 0 { x |= 0x80 }; out.append(x) } while v > 0
            return out
        }
        var out: [UInt8] = []
        for g in guids {
            let s = [UInt8](g.utf8)
            let inner = [0x0a] + varint(s.count) + s
            out += [0x0a] + varint(inner.count) + inner
        }
        return out
    }
}
