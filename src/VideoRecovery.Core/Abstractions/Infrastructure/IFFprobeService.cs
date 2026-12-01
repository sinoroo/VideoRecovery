using VideoRecovery.Core.Models;

namespace VideoRecovery.Core.Abstractions.Infrastructure;

/// <summary>
/// ffprobe 추상화. 외부 라이브러리(FFmpeg)를 Infrastructure 계층에서만
/// 호출하도록 상위 계층은 이 인터페이스에만 의존한다.
/// </summary>
public interface IFFprobeService
{
    /// <summary>지정 파일의 컨테이너/스트림 메타데이터를 수집한다.</summary>
    Task<VideoMetadata> ProbeAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// 첫 비디오 스트림을 실제 디코딩하며 패킷/프레임/디코더 오류 로그를 대응시켜
    /// 프레임 단위 무결성 지도를 만든다(원본 미변경). 오류는 해당 프레임 시각에 정확히 매핑된다.
    /// </summary>
    Task<FrameIntegrityMap> ScanFrameIntegrityAsync(string path, CancellationToken cancellationToken = default);
}
