---
applyTo: '**/*.xaml'
---

# XAML / View 규칙

- View는 **표시만**. 분석/복구/FFmpeg/파일 IO 코드 금지.
- code-behind는 `InitializeComponent()` + 순수 뷰 배선만.
- 모든 상호작용 요소(Button, TextBox, CheckBox, DataGrid 등)에 `AutomationProperties.AutomationId` 부여(FlaUI 대상).
- Material Design 리소스/스타일 사용(`MaterialDesignRaisedButton`, `materialDesign:Card`, `HintAssist.Hint` 등).
- 데이터는 `{Binding}`으로. Command는 `[RelayCommand]` 생성 이름(`XxxCommand`)에 바인딩.
- 긴 작업 중에는 진행률(`ProgressBar`)과 상태(`StatusText`)를 표시하고 취소 버튼을 활성화한다.
- 대화상자는 `materialDesign:DialogHost`(`RootDialogHost`)를 쓴다.

## AutomationId 네이밍 (기존 MainWindow 기준)
- 버튼: `<Action>Button` (예: `AnalyzeButton`, `RecoverSelectedButton`, `SaveRecoveredButton`).
- 입력: `<Field>TextBox` / `<Field>CheckBox` (예: `FolderTextBox`, `RecursiveCheckBox`).
- 목록: `<Name>Grid` (예: `ResultsGrid`).
- 상태 텍스트: `<Name>Text` (예: `StatusText`). 상세 패널 항목: `Detail<Name>` (예: `DetailRecoveryStatus`).
- 신규 AutomationId는 `tests/VideoRecovery.UiTests/MainWindowUiTests.cs`의 존재 확인 목록에도 추가한다.
