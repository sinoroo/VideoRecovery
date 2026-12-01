using VideoRecovery.Core.Models;

namespace VideoRecovery.Core.Abstractions.Analysis;

/// <summary>프레임 이상 탐지기. 프레임별 Analysis Score를 산출한다.</summary>
public interface IFrameAnalyzer
{
    /// <summary>프레임 단위 이상(급변/중복/깨짐 등)을 탐지한다.</summary>
    Task<FrameAnalysisResult> AnalyzeAsync(
        string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// 이미 수집된 무결성 지도와 손상 구간으로 프레임별 이상 점수를 만든다(재디코딩 없음).
    /// </summary>
    FrameAnalysisResult FromIntegrity(FrameIntegrityMap map, IReadOnlyList<DamagedRange> damagedRanges);
}
