using VideoRecovery.Core.Models;

namespace VideoRecovery.Core.Abstractions.Infrastructure;

/// <summary>디코드 테스트 중 보고되는 단일 오류.</summary>
public sealed class DecodeError
{
    /// <summary>오류 발생 프레임(알 수 없으면 null).</summary>
    public long? FrameIndex { get; init; }

    /// <summary>오류 발생 시각(초, 알 수 없으면 null).</summary>
    public double? TimeSeconds { get; init; }

    /// <summary>ffmpeg가 보고한 원본 메시지.</summary>
    public string Message { get; init; } = string.Empty;
}

/// <summary>ffmpeg CLI 추상화. 디코드 테스트/프레임 추출/재먹싱 등을 수행한다.</summary>
public interface IFFmpegService
{
    /// <summary>
    /// 전체 영상을 실제 디코딩하며 오류 위치를 수집한다(원본 미변경).
    /// </summary>
    Task<IReadOnlyList<DecodeError>> DecodeTestAsync(
        string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// 지정 프레임 인덱스의 썸네일/프레임을 추출하여 바이트로 반환한다.
    /// 프레임 유사도 분석에 사용된다.
    /// </summary>
    Task<byte[]> ExtractFrameAsync(
        string path, long frameIndex, CancellationToken cancellationToken = default);

    /// <summary>
    /// 컨테이너를 재먹싱(remux)하여 작업 영역에 새 파일을 만든다(스트림 복사).
    /// 원본은 변경하지 않는다.
    /// </summary>
    Task<bool> RemuxAsync(
        string inputPath, string outputPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// 손상 패킷/프레임을 버리고 정상 프레임만 재디코딩·재인코딩하여 새 파일을 만든다.
    /// 타임스탬프를 재정렬하며(Level 2 프레임 복구) 원본은 변경하지 않는다.
    /// </summary>
    Task<bool> ReencodeDropCorruptAsync(
        string inputPath, string outputPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// 지정한 손상 구간의 프레임을 제거하고 직전 정상 프레임을 유지(freeze)하여 같은 시간 슬롯을
    /// 채운 뒤 재인코딩한다. 영상 길이와 A/V 동기는 유지된다. 원본은 변경하지 않는다.
    /// </summary>
    /// <param name="inputPath">원본 경로.</param>
    /// <param name="outputPath">출력 경로(작업 영역).</param>
    /// <param name="ranges">교체할 손상 구간.</param>
    /// <param name="fps">출력 CFR 프레임레이트.</param>
    /// <param name="cancellationToken">취소 토큰.</param>
    Task<bool> ReencodeReplaceRangesAsync(
        string inputPath,
        string outputPath,
        IReadOnlyList<DamagedRange> ranges,
        double fps,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 기준 영상과 후보 영상을 시각 정렬하여 프레임별 PSNR을 계산한다(복구 전/후 비교).
    /// 비교할 수 없으면(해상도 불일치, ffmpeg 미설치 등) 빈 목록을 반환한다.
    /// </summary>
    Task<IReadOnlyList<FrameSimilarity>> CompareFramesAsync(
        string referencePath, string candidatePath, CancellationToken cancellationToken = default);
}
