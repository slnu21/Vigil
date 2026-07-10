# Vigil

화면 가장자리에 도킹해 살아있는 Claude Code 세션을 한눈에 보여주는 현황판.
*A screen-edge dashboard that keeps watch over your live Claude Code sessions.*

여러 터미널 탭에서 Claude Code를 동시에 돌릴 때, **어느 세션이 지금 나를 기다리는지**(도구 승인·응답 대기) 놓치지 않도록 화면 오른쪽 가장자리에 항상 떠 있습니다. 작업 표시줄과 같은 Windows **AppBar**(`SHAppBarMessage`)라, 창을 최대화해도 이 패널을 덮지 않고 남은 공간만 채웁니다 — 겹치는 오버레이가 아닙니다.

*When several Claude Code sessions run in parallel terminal tabs, Vigil docks to the right screen edge so you never miss **which one needs you** — awaiting a tool approval or your reply. It reserves real work area like the taskbar (via `SHAppBarMessage`), so maximized windows sit beside it, not over it.*

## 상태 / Status

| 상태 | 뜻 |
|---|---|
| 🟠 승인 대기 / awaiting permission | 도구 실행 허가 필요 |
| 🔵 내 차례 / my turn | 턴 종료, 응답 대기 |
| 🟢 동작 중 / working | 도구 실행 중 |
| ⚪ 유휴 / idle | 대기 |

## 빌드 / Build

```powershell
dotnet build src\Vigil\Vigil.csproj -c Release
```

Windows 10/11, .NET 8. 오프라인·로컬 전용, 외부 의존성 없음. *Offline, local-only, no external dependencies.*

## 라이선스 / License

MIT © slnu21 (SlnU)
