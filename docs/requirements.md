# 요구사항 — VideoRecovery

> ⚠️ 이 문서는 현재 코드와 `README.md`에서 **역으로 정리한 것**이다. 최초 개발 때 쓴 원본 요구사항 문서(README가 참조하는 13장/14장/16장)는 저장소에 없다. 원본이 있으면 이 파일을 원본으로 바꾸거나 해당 내용을 반영한다.

오래되었거나 손상된 영상 파일을 **스캔 → 분석 → 손상 탐지 → 다른 정상 영상과 비교 → 복구 전략 결정 → 복구 → 검증**까지 자동으로 수행하는 Windows 데스크톱 프로그램.

## 1. 기술 스택
- .NET 8 (LTS). App은 C# WPF(`net8.0-windows`), 나머지 모듈은 `net8.0`.
- UI: MaterialDesignThemes, MaterialDesignColors. MVVM: CommunityToolkit.Mvvm.
- DI: Microsoft.Extensions.DependencyInjection. 로깅: Serilog(Console + 일별 파일).
- 영상 처리: FFmpeg/FFprobe CLI. 경로는 `config/ffmpeg_config.ini`(`[FFmpeg]` FFmpegPath, FFprobePath, TimeoutMinutes). 없으면 PATH 탐색.
- 테스트: xUnit(+Moq, FluentAssertions), FlaUI(UIA3).

## 2. 핵심 설계 원칙
1. **원본 보존**: 원본은 읽기만. 모든 산출물은 격리된 작업 공간 세션 폴더에 만든다.
2. **자동화 우선**: 스캔→분석→분류→매칭→계획을 한 번에 수행(`IDiagnosisPipeline`). 손상 유형별 전략을 자동 결정(`IRecoveryPlanner`).
3. **라이브러리 활용**: 같은 폴더의 정상 영상을 reference 후보로 추천.
4. **신뢰도 제공**: 계획/매칭/복구 결과에 Confidence Score.
5. **단계 분리**: 각 복구 레벨은 `IRecoveryStrategy`로 독립 교체·재시도 가능. 가장 안전한 레벨부터 시도.
6. **견고성**: ffmpeg가 없거나 파일을 열 수 없어도 앱은 죽지 않고 해당 파일을 "열 수 없음(심각)"으로 보고.

## 3. 기능 요구

### 3.1 스캔
- 폴더(하위 폴더 포함 옵션)에서 영상 파일을 열거한다.

### 3.2 분석/진단
- 메타데이터(ffprobe): 컨테이너, 스트림, 코덱, 길이, 해상도, 프레임레이트.
- 디코드 테스트(ffmpeg): 오류 구간 탐지.
- 프레임 무결성: 디코더 오류를 정확한 프레임에 매핑하고, 프레임을 만들지 못한 패킷(누락)을 찾는다.
- GOP 손상 전파: 오류/누락 프레임부터 다음 키프레임 직전까지를 손상 구간으로 본다.
- 오디오 분석, 손상 유형 분류(`CorruptionType`), 건강도/심각도(`HealthSeverity`).

### 3.3 Cross-Video 매칭
- 정상 영상과의 유사도(메타데이터, 프레임), 시간축 정렬, 다른 영상 내용 혼입(contamination) 탐지.

### 3.4 복구 계획/실행 (`RecoveryLevel`)
| Level | 내용 |
|-------|------|
| 1 | Container/Index/Timestamp 복구(remux 등) |
| 2 | Frame 복구: 손상 구간 프레임 제거, 직전 정상 프레임 유지, 재인코딩. 길이·A/V 동기 유지 |
| 3 | Cross-Video 복구: reference 영상의 매칭 구간으로 손상 구간 대체 |
| 4 | AI 복구: 프레임 보간, 초해상, 아티팩트 제거 |

### 3.5 검증
- 복구본의 디코드 오류 수와 원본 대비 손상 구간 프레임 품질(PSNR)을 비교한다.
- 깨진 화면이 그대로 남아 있으면 "개선 안 됨"으로 판정하고 원인/개선 방안을 표시한다.

### 3.6 UI
- 폴더 선택/입력, 하위 폴더 옵션, 분석 시작/취소, 진행률·상태 표시.
- 결과 그리드: 파일명 · 크기 · 심각도 · 손상 유형 · 복구 가능성 · 추천 방법 · Reference.
- 행 선택 시 상세 패널. 선택/전체 복구, 복구 상태·검증 결과, 복구본 저장·폴더 열기.
- 모든 상호작용 요소에 AutomationId.

## 4. 로깅 대상
App Start/Exit, FFmpeg/FFprobe 경로, 스캔 시작/완료, 파일별 진단 결과, 복구 시작/레벨/결과, 검증 판정, FFmpeg 실패, 처리되지 않은 예외.

## 5. Phase 로드맵
| Phase | 내용 |
|-------|------|
| 1 | 분석/진단 (스캔·메타데이터·디코드 테스트·손상 구간) |
| 2 | 기본 복구 (Level 1~2) + Executor/Validator |
| 3 | Cross-Video 분석 (유사도/시간축/contamination) 파이프라인 통합 |
| 4 | Cross-Video 복구 (Level 3) |
| 5 | AI 복구 (Level 4) |

진행 상태는 `README.md` 로드맵 표에서 관리한다.

## 6. 테스트
- Unit: 파서, 필터 조립, GOP 계산, Planner/Executor/Validator, ViewModel.
- UI(FlaUI): 메인 윈도우 로드, 핵심 컨트롤 존재, 버튼 활성 조건.
- E2E(QA): `samples/`의 실제 손상 영상으로 분석→복구→검증, 원본 불변 확인.

## 7. Harness Agent ↔ 인터페이스 매핑 (도메인 관점)
| 도메인 Agent | 인터페이스 |
|--------------|-----------|
| Scanner | `IVideoStorageScanner` |
| Video Analysis | `IVideoAnalyzer`, `IFrameAnalyzer`, `IAudioAnalyzer` |
| Corruption Detection | `ICorruptionDetector`, `IHealthAnalyzer` |
| Cross Video Analysis | `IVideoMatcher`, `IFrameMatcher`, `ISimilarityEngine`, `IFeatureMatcher` |
| Recovery Planning | `IRecoveryPlanner` |
| Recovery | `IRecoveryStrategy`(`IContainerRecovery`/`IFrameRecovery`/`ICrossVideoRecovery`), `IRecoveryExecutor` |
| Validation | `IRecoveryValidator` |
| AI Recovery | `IAIInferenceEngine`, `IFrameInterpolation`, `ISuperResolution`, `IArtifactRemoval` |

개발 프로세스 Agent(Planner/Architect/Developer/Reviewer/QA)는 `.github/agents/` 참조.
