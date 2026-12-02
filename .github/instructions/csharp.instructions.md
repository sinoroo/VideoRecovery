---
applyTo: '**/*.cs'
---

# C# 규칙 (모든 .cs)

- file-scoped namespace, `Nullable` enable, `ImplicitUsings` enable.
- 공개 타입/멤버에 XML `<summary>` 주석.
- 비동기: `Task` 반환 + `CancellationToken` 파라미터(끝까지 전달), 라이브러리 프로젝트에서는 `ConfigureAwait(false)`.
- `IDisposable` 구현 시 이벤트 구독 해제.
- 예외는 삼키지 말고 `ILogger<T>`로 기록. 사용자에게 보일 실패는 결과 모델(예: `RecoveryOutcome`, `ValidationResult`)로 전달.
- 모델은 가능하면 불변 `record`.

## 모듈 규칙
- `Core`: Models / Enums / `Abstractions/<Area>/I*.cs`만. 다른 프로젝트·WPF·외부 패키지 참조 금지.
- `Infrastructure`: FFmpeg/FFprobe 실행(`ProcessRunner`), CLI 인자·필터 조립(`FFmpegFilters`), 출력 파싱(`*Parser`), 파일 시스템, 작업 공간.
- `Scanner` / `Analysis` / `CrossMatch` / `Recovery` / `AI`: `Core`만 참조. 서로 참조 금지. 외부 프로세스 직접 실행 금지.
- `App`: ViewModel / View / App Services / DI. 인터페이스에만 의존.

## 영상 처리 규칙
- 원본 경로에 쓰지 않는다. 출력 경로는 `IWorkspaceManager`에서 받는다.
- 프로세스 인자의 파일 경로는 인용한다(공백·한글 경로). 타임아웃은 `FFmpegOptions`에서.
- 큰 출력(프레임/패킷 목록)은 스트리밍으로 파싱한다. 전부 메모리에 올리지 않는다.
- 분석 임계값(PSNR, 오류 수 등)은 이름 있는 상수로 두고 근거를 주석에 적는다.
- 미구현 Phase: `throw new NotImplementedException("Phase N: …")`.

## MVVM (ViewModel)
- `CommunityToolkit.Mvvm` 사용: `[ObservableProperty]`, `[RelayCommand]`, `partial class`.
- 구현 클래스가 아닌 **인터페이스**에 의존(파일/폴더 대화상자도 `IFolderPickerService`/`IFileSaveService`로).
- 긴 작업 명령은 `AsyncRelayCommand` + 취소 지원.
- UI 스레드 마셜링은 `Application.Current?.Dispatcher`로, null 가드 포함(테스트 대비).
