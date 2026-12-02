# Copilot Instructions — VideoRecovery

손상된 영상 파일을 **스캔 → 분석 → 손상 탐지 → 정상 영상과 비교 → 복구 전략 결정 → 복구 → 검증**하는 WPF Desktop Application.
이 파일은 저장소 전역 규칙이다. 모든 Copilot/Agent 작업은 이 규칙을 따른다.

## 1. Product

- .NET 8 (LTS). Core/모듈은 `net8.0`, App은 `net8.0-windows` (C# WPF).
- UI: MaterialDesignThemes. MVVM: CommunityToolkit.Mvvm. DI: `Microsoft.Extensions.DependencyInjection`. 로깅: Serilog.
- 영상 처리: FFmpeg/FFprobe **CLI** (`ProcessRunner` 경유). 설정: `src/VideoRecovery.App/config/ffmpeg_config.ini`.
- 요구사항: `docs/requirements.md`. Phase 로드맵: `docs/requirements.md` §5, 현재 진행 상태: `README.md`.

## 2. Layer / Project map

| Project | 책임 |
|---------|------|
| `src/VideoRecovery.Core` | Models, Enums, `Abstractions/<Area>/I*.cs` (모든 인터페이스). 외부 의존 없음 |
| `src/VideoRecovery.Infrastructure` | FFmpeg/FFprobe 실행·필터 조립·출력 파싱(`FFmpeg/`), 파일 시스템·작업 공간(`FileSystem/`) |
| `src/VideoRecovery.Scanner` | 저장소 스캔(`IVideoStorageScanner`) |
| `src/VideoRecovery.Analysis` | 메타데이터/프레임/오디오 분석, 손상 탐지, 건강도, GOP 손상 구간 계산 |
| `src/VideoRecovery.CrossMatch` | 영상 간 유사도·프레임 매칭 |
| `src/VideoRecovery.Recovery` | 복구 계획, Container/Frame/CrossVideo 복구 전략, Executor, Validator |
| `src/VideoRecovery.AI` | AI 추론 추상화(현재 Null 구현) |
| `src/VideoRecovery.App` | Views(XAML), ViewModels, App Services(`DiagnosisPipeline` 등), DI 부트스트랩 |
| `tests/VideoRecovery.UnitTests` | xUnit + Moq + FluentAssertions |
| `tests/VideoRecovery.UiTests` | FlaUI(UIA3) UI 자동화 |

의존 방향(별 모양): `App → {Infrastructure, Scanner, Analysis, CrossMatch, Recovery, AI} → Core`.
- 모듈끼리 서로 참조 금지(예: Recovery → Analysis ❌). 필요하면 Core 인터페이스를 주입받는다.
- Core는 어떤 프로젝트도 참조하지 않는다.

## 3. Hard rules (절대 규칙)

1. **원본 불변**: 입력 영상은 읽기만 한다. 모든 산출물은 `IWorkspaceManager` 세션 폴더에 만든다. 원본 경로에 쓰기/덮어쓰기/삭제 금지.
2. **FFmpeg은 Infrastructure에서만**: 프로세스 실행·CLI 인자/필터 조립·출력 파싱은 Infrastructure에만 둔다. 상위는 `IFFmpegService`/`IFFprobeService`에만 의존.
3. **계약 먼저**: 새 서비스 = `Core/Abstractions/<Area>/I*.cs` → 해당 모듈에 구현 → `App/App.xaml.cs`에 DI 등록.
4. **복구는 반드시 검증**: 모든 복구 결과는 `IRecoveryValidator`를 거쳐 `ValidationResult`와 Confidence를 남긴다. "디코드 오류 감소"만으로 성공 판정 금지(손상 구간 프레임 품질 비교 포함).
5. **미구현 단계는 명시적 스텁**: 이후 Phase 기능은 `NotImplementedException("Phase N: …")`처럼 담당 Phase를 메시지에 적는다. 성공처럼 조용히 반환 금지.
6. **긴 작업은 취소 가능**: 스캔/분석/복구는 `async Task` + `CancellationToken`(필요 시 `IProgress<T>`). UI 스레드 차단 금지.
7. View(XAML/code-behind)에 로직 금지. ViewModel은 인터페이스에만 의존.
8. 모든 상호작용 UI 요소에 `AutomationProperties.AutomationId`.
9. 주요 이벤트(App Start/Exit, 스캔 시작/완료, 파일별 진단 결과, 복구 시작/결과/검증 판정, FFmpeg 실패, 예외)는 Serilog로 로깅.
10. 경로/타임아웃 등 설정 하드코딩 금지 → `ffmpeg_config.ini`(`FFmpegConfigLoader`). 분석 임계값은 이름 있는 상수/옵션으로.

## 4. Definition of Done

`docs/DoD.md`를 따른다. 요약: 레이어/계약 준수 + 원본 불변 + 빌드 0 error + Unit 통과 + (UI 변경 시) FlaUI 통과 + (분석/복구 로직 변경 시) 샘플 영상 E2E 확인 + Reviewer/QA 승인 + handoff 커밋.

## 5. Multi-Agent harness

역할별 Agent는 `.github/agents/*.agent.md` (VS Code custom agent: 지침 + 도구 + 다음 단계 handoff 버튼).
컨텍스트 최소화 규칙은 `.github/CAVEMAN.md`를 **항상** 준수한다.

- 신규 기능 / Phase 진행: Planner → Architect → Developer → Reviewer → QA (`.github/prompts/new-feature.prompt.md`).
- 버그 수정: Developer → Reviewer → QA 단축 경로 (`.github/prompts/fix-bug.prompt.md`).
- Agent 간 인수인계는 대화가 아니라 `docs/handoffs/`의 산출물 파일로 한다. **handoff 파일은 코드와 같은 커밋에 포함한다.**

## 6. Build & Test 명령

```powershell
dotnet build VideoRecovery.sln
dotnet test tests/VideoRecovery.UnitTests/VideoRecovery.UnitTests.csproj
dotnet test tests/VideoRecovery.UiTests/VideoRecovery.UiTests.csproj   # 데스크톱 세션 필요
dotnet run --project src/VideoRecovery.App/VideoRecovery.App.csproj   # 수동/E2E 확인
```

E2E 확인용 샘플 영상은 `samples/`(gitignore)에 둔다. ffmpeg/ffprobe가 PATH 또는 `ffmpeg_config.ini`에 있어야 한다.
로그: `AppPaths.LogDirectory`(Serilog 일별 파일).

## 7. Coding conventions

- Nullable enable, ImplicitUsings enable, file-scoped namespace (`Directory.Build.props`).
- CommunityToolkit.Mvvm: `[ObservableProperty]`, `[RelayCommand]`, `partial class`.
- 공개 타입/멤버에 XML 요약 주석.
- `.editorconfig`를 따른다.
