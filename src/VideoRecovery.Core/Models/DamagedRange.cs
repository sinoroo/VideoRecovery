namespace VideoRecovery.Core.Models;

/// <summary>
/// 시각적으로 손상된 연속 프레임 구간. 디코드 오류/누락 프레임에서 시작하여
/// 다음 키프레임 직전까지(참조 프레임 오염 전파) 이어진다.
/// 예) Frame 32 ~ 53 (1.067s ~ 1.767s): 32번 P프레임 디코드 오류 → 54번 키프레임까지 전파.
/// </summary>
public sealed class DamagedRange
{
    /// <summary>구간 시작 프레임(포함).</summary>
    public long StartFrame { get; init; }

    /// <summary>구간 끝 프레임(포함).</summary>
    public long EndFrame { get; init; }

    /// <summary>시작 프레임 pts(초).</summary>
    public double StartSeconds { get; init; }

    /// <summary>끝 프레임 pts(초).</summary>
    public double EndSeconds { get; init; }

    /// <summary>구간 내 디코드 오류 프레임 수.</summary>
    public int ErrorFrames { get; init; }

    /// <summary>구간 내 누락(디코더 미출력) 프레임 수.</summary>
    public int MissingFrames { get; init; }

    /// <summary>구간이 영상 끝까지 이어지는지(뒤따르는 키프레임 없음) 여부.</summary>
    public bool ReachesEnd { get; init; }

    /// <summary>원인 설명(최초 디코더 메시지 등).</summary>
    public string? Detail { get; init; }

    /// <summary>구간 길이(프레임 수).</summary>
    public long FrameLength => EndFrame - StartFrame + 1;

    /// <summary>지정 시각(초)이 구간 안에 있는지 여부. <paramref name="tolerance"/>만큼 양끝을 확장한다.</summary>
    public bool Contains(double seconds, double tolerance = 0)
        => seconds >= StartSeconds - tolerance && seconds <= EndSeconds + tolerance;

    public override string ToString()
        => $"Frame {StartFrame}~{EndFrame} ({StartSeconds:0.000}s~{EndSeconds:0.000}s)";
}
