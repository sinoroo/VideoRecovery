---
applyTo: 'tests/**/*.cs'
---

# 테스트 규칙

- 프레임워크: xUnit + Moq + FluentAssertions.
- 명명: `Method_Scenario_ExpectedResult`.
- Arrange/Act/Assert 구분.
- 공용 테스트 데이터/빌더는 `TestData.cs`에 둔다.

## Unit (`VideoRecovery.UnitTests`)
- **실제 ffmpeg/ffprobe를 실행하지 않는다.** `IFFmpegService`/`IFFprobeService`는 Moq로 대체.
- 파서(`FrameIntegrityParser` 등)는 실제 ffprobe 출력에서 잘라낸 짧은 텍스트를 입력으로 테스트한다.
- 필터/인자 조립(`FFmpegFilters`)은 생성된 문자열을 검증한다.
- 계산 로직(`GopDamageCalculator`, `RecoveryPlanner`, `RecoveryValidator`, `RecoveryExecutor`)은 경계값을 포함해 테스트한다: 손상 없음, 첫/마지막 프레임 손상, 키프레임 직전 손상, 연속 구간 병합.
- 버그 수정은 버그를 재현하는 테스트를 먼저 추가한다.
- ViewModel 테스트는 `Application.Current`가 null인 환경에서 동작해야 함(동기 실행 경로).
- 파일 IO 테스트는 `Path.GetTempPath()` 하위 임시 폴더 사용 후 정리. 영상 바이너리를 저장소에 커밋하지 않는다.

## UI (`VideoRecovery.UiTests`, FlaUI/UIA3)
- `AutomationId`로만 요소를 찾는다(텍스트/좌표 금지).
- `ApplicationFixture`(collection fixture)로 앱 1회 실행 공유.
- 실패/주요 단계에서 `fixture.Capture(name)`으로 스크린샷 저장(`ui-artifacts/`).
- ffmpeg/샘플 영상에 의존하는 시나리오는 UI 테스트에 넣지 않는다(QA E2E에서 확인).
- 데스크톱 세션 필요. CI에서는 UI 러너/에이전트에서만 실행.
