# 아키텍처

## 프로젝트 & 의존 방향

```
                    ┌──────────────────────────────────────┐
                    │ VideoRecovery.App (WPF)               │
                    │  Views ─ ViewModels ─ App Services    │
                    │  App.xaml.cs = DI + Serilog 부트스트랩 │
                    └──────────────────┬───────────────────┘
                                       │ 조립(DI) / 인터페이스 의존
   ┌─────────────┬──────────┬──────────┼───────────┬───────────┬──────┐
   ▼             ▼          ▼          ▼           ▼           ▼
Infrastructure  Scanner   Analysis  CrossMatch   Recovery      AI
(FFmpeg/FS)                                                  (Null)
   └─────────────┴──────────┴──────────┬───────────┴───────────┴──────┘
                                       ▼
                    ┌──────────────────────────────────────┐
                    │ VideoRecovery.Core                    │
                    │  Models / Enums / Abstractions/<Area> │
                    └──────────────────────────────────────┘
```

- 모든 모듈은 Core만 참조한다. 모듈끼리 서로 참조하지 않는다.
- 모듈이 다른 모듈의 기능이 필요하면 Core 인터페이스를 생성자 주입으로 받는다(예: Analysis가 `IFFprobeService` 사용).
- Abstractions 영역: `AI`, `Analysis`, `CrossMatch`, `Infrastructure`, `Recovery`, `Scanner`.

## 진단 흐름 (`IDiagnosisPipeline`, App)

```
[폴더] → IVideoStorageScanner.ScanAsync
   → 파일별:
       IHealthAnalyzer.AnalyzeAsync → HealthReport
          ├ IVideoAnalyzer  (ffprobe 메타데이터)
          ├ IFrameAnalyzer  (프레임 무결성: ffprobe show_log/packets/frames → FrameIntegrityMap,
          │                  GopDamageCalculator로 GOP 손상 전파 → DamagedRange)
          ├ IAudioAnalyzer
          └ IFFmpegService  (디코드 테스트)
       ICorruptionDetector.Classify(health) → CorruptionReport (손상 유형/심각도)
       IVideoMatcher.FindCandidates(meta, library) → reference 후보(정상 영상)
       IRecoveryPlanner.CreatePlan(corruption, candidates) → RecoveryPlan (레벨/전략/Confidence)
   → DiagnosisResult → MainViewModel → ResultsGrid
```

## 복구 흐름 (`IRecoveryExecutor`, Recovery)

```
RecoveryPlan
   → IWorkspaceManager.CreateSession (원본과 분리된 폴더)
   → 낮은 레벨부터 IRecoveryStrategy 시도
        L1 IContainerRecovery   (remux/index/timestamp)
        L2 IFrameRecovery       (손상 구간 제거 + 직전 프레임 유지 + 재인코딩, FFmpegFilters)
        L3 ICrossVideoRecovery  (Phase 4 스텁)
        L4 AI                   (Phase 5 스텁)
   → IRecoveryValidator (디코드 오류 + 손상 구간 PSNR 비교 → ValidationResult)
   → RecoveryOutcome → UI(DetailRecoveryStatus) / IFileSaveService로 저장
```

## DI 등록 (`src/VideoRecovery.App/App.xaml.cs`)
- 전부 Singleton.
- Infrastructure: `FFmpegOptions`(ini → `FFmpegLocator`), `IFFprobeService`, `IFFmpegService`, `IFileSystemService`, `IWorkspaceManager`.
- Scanner: `IVideoStorageScanner`.
- Analysis: `IVideoAnalyzer`, `IFrameAnalyzer`, `IAudioAnalyzer`, `ICorruptionDetector`, `IHealthAnalyzer`.
- CrossMatch: `ISimilarityEngine`, `IFeatureMatcher`, `IVideoMatcher`, `IFrameMatcher`.
- Recovery: `IRecoveryPlanner`, `IContainerRecovery`, `IFrameRecovery`, `ICrossVideoRecovery`, `IRecoveryValidator`, `IRecoveryStrategy`(위 3개를 다중 등록), `IRecoveryExecutor`.
- AI: `IAIInferenceEngine`(Null), `IFrameInterpolation`, `ISuperResolution`, `IArtifactRemoval`.
- App: `IFolderPickerService`, `IFileSaveService`, `IDiagnosisPipeline`, `MainViewModel`, `MainWindow`.

## 화면
- 단일 `MainWindow` (일반 창, 화면 중앙 시작) + `RootDialogHost`.
- 상단: 폴더 입력/찾기/하위 폴더 옵션/분석/취소/선택 복구/전체 복구.
- 중앙: `ResultsGrid` (`DiagnosisRowViewModel` 목록). 하단/측면: `DetailPanel`.
- 진행: `ProgressBar`, `StatusText`.

## 설정 & 경로 (`AppPaths`)
- `config/ffmpeg_config.ini` — FFmpeg/FFprobe 경로, 타임아웃.
- 로그 — `AppPaths.LogDirectory` (Serilog 일별 롤링).
