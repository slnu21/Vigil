# Vigil — 다른 PC에 설치 / Install on another PC

살아있는 Claude Code 세션 현황판. 화면 오른쪽 가장자리에 슬림 레일로 도킹해 세션 상태·컨텍스트·5시간/7일 예산·픽셀 펫·메모를 보여줍니다.
A dashboard for live Claude Code sessions — docks a slim rail to the right screen edge showing status, context, 5h/7d budget, pixel pets, and a memo.

## 전제조건 / Prerequisites

- **Windows 10 1809+ / Windows 11** (x64)
- **Claude Code 설치됨** (훅 지원 버전). / Claude Code installed.
- 5시간/7일 예산 표시는 `rate_limits`를 statusline에 넘기는 **최신 Claude Code + 구독**이 필요합니다. / The 5h/7d budget needs a recent Claude Code that passes `rate_limits` to the statusline, plus a subscription with limits.
- .NET 런타임은 **불필요** (이 번들은 자체 포함). / **No .NET runtime needed** — this bundle is self-contained.

## 설치 / Install

1. 이 폴더(또는 `Vigil-portable.zip` 압축 해제본)를 대상 PC로 복사합니다.
   Copy this folder (or the extracted `Vigil-portable.zip`) to the target PC.
2. 폴더 안에서 PowerShell로 실행:
   Run in PowerShell from inside the folder:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```

3. 아무 Claude Code 세션에서 활동하면(입력/응답) 훅·statusline이 반영됩니다.
   Interact with any Claude Code session so the hooks and statusline take effect.

### 옵션 / Options

| 플래그 | 설명 |
|---|---|
| `-NoStatusline` | 5시간/7일 예산 tee를 건너뜀 (컨텍스트·세션 카드는 정상). Skip the budget tee. |
| `-AutoStart` | 로그인 시 자동 시작 바로가기 추가. Add a login-time startup shortcut. |
| `-NoLaunch` | 설치 후 바로 실행하지 않음. Don't launch after install. |

## 설치되는 것 / What it installs

| 항목 | 위치 |
|---|---|
| 본체 Vigil.exe (+런타임) | `%LOCALAPPDATA%\Vigil\app\` |
| beacon.exe (훅 바이너리) | `%LOCALAPPDATA%\Vigil\bin\` |
| 펫 스프라이트 | `%LOCALAPPDATA%\Vigil\sprites\` |
| 훅 5개 | `~/.claude/settings.json` (기존 훅 **보존** — vigil 항목만 추가) |
| statusline tee | `~/.claude/vigil-statusline-wrap.sh` (기존 statusline에 위임) |
| 설정·메모 | `%APPDATA%\Vigil\` (첫 실행 시 생성) |

`settings.json`은 수정 전 `settings.json.bak-vigil`로 백업됩니다. statusline은 기존 것을 감싸(wrap) 그대로 실행하면서 사용량만 Vigil로 복사합니다.
`settings.json` is backed up to `settings.json.bak-vigil` first. The statusline is *wrapped* — your original still runs; usage is copied to Vigil.

## 제거 / Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1          # 설정·메모 유지 / keep settings + memo
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -Purge   # 전부 삭제 / remove everything
```

훅·statusline이 원복되고(다른 도구의 훅은 유지) 설치 파일이 제거됩니다.
Hooks and statusline are restored (other tools' hooks kept) and installed files removed.

## 사용 / Using it

- 오른쪽 가장자리 레일의 펼침 버튼(`‹`)을 눌러 카드·예산·메모를 봅니다. 다시 누르면 접힙니다.
  Click the rail's expand button (`‹`) to see cards, budget, and memo; click again to collapse.
- 모니터 선택은 펼침 헤더의 톱니바퀴(⚙). / Choose the monitor via the gear in the flyout header.
- 종료는 ✕. / Exit with ✕.

## 참고 / Notes

- 전체화면 앱이 떠 있으면 Vigil은 자동으로 뒤로 숨습니다(의도된 동작). / Vigil hides behind full-screen apps by design.
- 예산 값은 statusline이 렌더될 때(세션 활동 시) 갱신됩니다. / Budget updates when the statusline renders (on session activity).
