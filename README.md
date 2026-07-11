# Vigil

화면 가장자리에 도킹해 살아있는 Claude Code 세션을 한눈에 보여주는 현황판.
*A screen-edge dashboard that keeps watch over your live Claude Code sessions.*

여러 터미널 탭에서 Claude Code를 동시에 돌릴 때, **어느 세션이 지금 나를 기다리는지**(도구 승인·응답 대기) 놓치지 않도록 화면 오른쪽 가장자리에 항상 떠 있습니다. 작업 표시줄과 같은 Windows **AppBar**(`SHAppBarMessage`)라, 창을 최대화해도 이 패널을 덮지 않고 남은 공간만 채웁니다 — 겹치는 오버레이가 아닙니다.

*When several Claude Code sessions run in parallel terminal tabs, Vigil docks to the right screen edge so you never miss **which one needs you** — awaiting a tool approval or your reply. It reserves real work area like the taskbar (via `SHAppBarMessage`), so maximized windows sit beside it, not over it.*

Windows 전용 · WPF · .NET 8 · **NuGet 의존성 0** · 오프라인/로컬 전용.
Windows-only · WPF · .NET 8 · **zero NuGet dependencies** · fully offline/local.

<p align="center">
  <img src="assets/vigil-screenshot.png" alt="Vigil expanded flyout" width="360">
</p>

접힘 상태는 **56px 레일**만 상시 예약(화면 3%). 레일의 `‹` 버튼을 누르면 카드가 **오버레이로 펼쳐집니다**(작업 영역 재예약 없음 → 창이 안 밀림).
Collapsed, only a **56px rail** is reserved (3% of screen). The `‹` button expands the full panel as an overlay.

## 무엇을 보여주나 / What it shows

- **세션별 상태** — 아래 표. 경과 시간·프로젝트·브랜치·AI 제목·실행 중인 도구.
  Per-session status (below), elapsed time, project·branch·title·running tool.
- **컨텍스트 사용량** — 세션마다 정확한 % 와 토큰 수(`346k / 1000k`).
  Exact per-session context usage, with token counts.
- **5시간 / 7일 구독 예산** — 남은 %, 초기화 카운트다운, 색으로 위험도 표시.
  5-hour / 7-day subscription budget — remaining %, reset countdown, colour-coded.
- **세션마다 픽셀 펫** — 상태를 애니메이션으로(달리기=동작 중, 둥지에서 잠=유휴, 앉음=대기). 5종 무작위 배정.
  A pixel pet per session, animated by state. 5 animals, randomly assigned.
- **빠른 메모** — 세션 간 TODO·스니펫을 적어두는 상시 메모장(로컬 저장).
  A persistent quick-memo for cross-session notes.

| 상태 | 뜻 |
|---|---|
| 🟠 승인 대기 / awaiting permission | 도구 실행 허가 필요 |
| 🔵 내 차례 / my turn | 턴 종료, 응답 대기 |
| 🟢 동작 중 / working | 도구 실행 중 |
| ⚪ 유휴 / idle | 대기 |

## 설치 / Install

**포터블 설치본(권장, .NET 런타임 불필요)** — [Releases](../../releases)에서 `Vigil-portable-*.zip`을 받아 대상 PC에서 압축 해제 후:
Grab `Vigil-portable-*.zip` from [Releases](../../releases), extract on the target PC, then:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

훅 5개를 `~/.claude/settings.json`에 **병합**(기존 훅 보존)하고 statusline을 감싸 5h/7d 예산을 수집합니다. 제거는 `uninstall.ps1`. 자세한 내용은 번들의 `README.md`.
Merges 5 hooks into `~/.claude/settings.json` (preserving existing ones) and wraps the statusline to collect the budget. Remove with `uninstall.ps1`.

**전제조건 / Prerequisites**: Windows 10 1809+ · Claude Code 설치 · (예산 표시엔 `rate_limits`를 주는 최신 Claude Code + 구독).

## 소스에서 빌드 / Build from source

```powershell
dotnet build src\Vigil\Vigil.csproj -c Release
.\src\Vigil\bin\Release\net8.0-windows10.0.19041.0\Vigil.exe

.\tools\install-beacon.ps1   # 훅 바이너리 설치 / install the hook binary
.\tools\prep-sprites.ps1     # 스프라이트 투명화·배포 / key + deploy sprites
.\tools\publish.ps1          # 포터블 번들 생성 / build the portable bundle
```

Windows 10/11, .NET 8. SDK 핀 `global.json`(8.0.420). 검증 = 클린 빌드(경고 0) + 앱 기동·도킹 확인.

## 어떻게 동작하나 / How it works

- 훅 바이너리 `beacon`이 세션 이벤트를 `%LOCALAPPDATA%\Vigil\sessions\<id>.json`에 스풀 → 보드가 `FileSystemWatcher`로 감시.
- statusline 래퍼가 컨텍스트·`rate_limits`를 `%LOCALAPPDATA%\Vigil\usage\`로 tee → 예산·정확 컨텍스트.
- 도킹은 `SHAppBarMessage`(AppBar). 좌표는 물리 픽셀/가상 스크린, 두께만 예약하고 창은 오버레이로 확장.
- **왜 훅이 필요한가**: 트랜스크립트만으론 "승인 대기"와 "빌드 실행 중"을 구분 못 함 — 상태 진실은 Notification 훅에만 있음.

## 라이선스 / License

[MIT](LICENSE) © slnu21 (SlnU)
