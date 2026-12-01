namespace VideoRecovery.Core.Models;

/// <summary>
/// 단일 비디오 패킷(프레임 슬롯)의 디코드 무결성 정보. 표시 순서(pts) 기준으로 정렬된다.
/// </summary>
public sealed class FrameIntegrityEntry
{
    /// <summary>표시 순서 프레임 인덱스(0-based).</summary>
    public long Index { get; init; }

    /// <summary>프레젠테이션 타임스탬프(초).</summary>
    public double PtsSeconds { get; init; }

    /// <summary>키프레임(IDR/동기 샘플) 여부. 손상 전파는 다음 키프레임에서 멈춘다.</summary>
    public bool IsKeyFrame { get; init; }

    /// <summary>디코더가 이 패킷으로부터 프레임을 출력했는지 여부(false면 누락 프레임).</summary>
    public bool Decoded { get; init; } = true;

    /// <summary>디코딩 중 오류(매크로블록 손상/은닉)가 보고되었는지 여부.</summary>
    public bool HasDecodeError { get; init; }

    /// <summary>디코더 오류 메시지(있는 경우).</summary>
    public string? Message { get; init; }

    /// <summary>직접 손상(오류 또는 누락) 프레임 여부.</summary>
    public bool IsDirectlyDamaged => HasDecodeError || !Decoded;
}

/// <summary>
/// 영상 전체의 프레임 단위 디코드 무결성 지도. 패킷과 디코드된 프레임,
/// 프레임별 디코더 오류 로그를 대응시켜 만든다(Infrastructure의 ffprobe 스캔 결과).
/// </summary>
public sealed class FrameIntegrityMap
{
    /// <summary>대상 파일 경로.</summary>
    public required string FullPath { get; init; }

    /// <summary>스캔 성공 여부. false면 <see cref="Error"/>에 사유가 있다.</summary>
    public bool Available { get; init; }

    /// <summary>스캔 실패 사유(있는 경우).</summary>
    public string? Error { get; init; }

    /// <summary>표시 순서로 정렬된 프레임 슬롯 목록.</summary>
    public IReadOnlyList<FrameIntegrityEntry> Frames { get; init; } = Array.Empty<FrameIntegrityEntry>();

    /// <summary>디코드 오류가 보고된 프레임 수.</summary>
    public int ErrorFrameCount => Frames.Count(f => f.HasDecodeError);

    /// <summary>디코더가 출력하지 못한(누락) 프레임 수.</summary>
    public int MissingFrameCount => Frames.Count(f => !f.Decoded);

    /// <summary>실패 결과를 만든다.</summary>
    public static FrameIntegrityMap Unavailable(string path, string? error) => new()
    {
        FullPath = path,
        Available = false,
        Error = error
    };
}
