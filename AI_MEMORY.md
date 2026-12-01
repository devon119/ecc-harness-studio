# AI_MEMORY.md — ECCSELECTION 專案長期記憶

> 本文件為跨 Session 的專案真理之源，記錄技術決策、核心契約與關鍵限制。

---

## 1. 專案基本定位
- **專案名稱**：`ECCSELECTION`（ECC Harness Selector Web App）
- **專案路徑**：`D:\T01_GIT\ECCSELECTION`
- **技術棧**：ASP.NET Core MVC（`.NET 10`）+ EF Core + SQLite（`eccselection.db`）+ Bootstrap 5 + xUnit（`ECCSELECTION.Tests`）
- **使用者主力技術棧偏好**：.NET Web MVC、Android（Kotlin/Java）、MS SQL Server / SQLite、MVC 架構。

---

## 2. 核心架構與資料契約（不可破壞）
1. **GitHub 增量同步（`GitHubSyncService`）**：
   - 來源：`affaan-m/ECC`（`git/trees/main?recursive=1` + `raw.githubusercontent.com/affaan-m/ECC/main/...`）。
   - 以 `EccComponents.Path` 為唯一索引、`Sha` 為變更比對基準。
   - **人工編輯保護**：`IsManuallyEdited == true` 的元件在同步時不得覆蓋 `SummaryZh`、`SdlcRoles`、`TechStacks`、`ArchStyles` 與 `UsageGuide`。
   - **軟刪除**：GitHub 移除的檔案將 `IsActive` 設為 `false`，保留歷史紀錄。
   - **非阻塞降級**：未設定 `LlmEnrichment:ApiKey` 時純走 YAML Frontmatter + 確定性規則推斷，不得阻塞同步。
2. **確定性問券配對與相容性契約（`RecommendationService` / `WizardCompatibility`）**：
   - 依 SDLC 角色（`SA`, `SD`, `PG_FE`, `PG_BE`, `PG_DB`, `PG_TEST`, `QA`）、技術棧（含衝突語言排除與 `common` 加權）、架構風格與模式（`Compact` / `Comprehensive`）進行可預期計分，不依賴執行期 LLM。
   - **專案型態連動相容性（`WizardCompatibility`）**：作為前後端單一真理來源，限制 `ProjectType`（`Web` / `Mobile` / `API` / `Fullstack` / `Game`）與 `ProjectLifecycle`（`Greenfield` / `Brownfield`）對應之合法 `ArchStyle`（含 `ECS`）、`TechStacks`（含 `luau`, `godot`, `cpp`）與 `SdlcRoles`，前端即時停用不適用選項，後端 `WizardController` 強制驗證。
   - **以 Agent 為核心的配套套組與 ZIP 下載**：`RecommendationService.BuildAgentSuites` 以 Lead Agent 為核心自動配對 Skill / Rule / Command；`HarnessBundleService` 依使用者勾選的 `SelectedComponentIds` 從 GitHub Raw URL 下載真實檔案，按 `.claude/` 建議路徑打包成 `ecc-harness-bundle.zip`（含 `README_HARNESS.md`，若個別失敗附註 `DOWNLOAD_ERRORS.txt`）。
3. **錯誤處理鐵律**：
   - 嚴禁空的 `catch` 區塊；外部 HTTP（GitHub / LLM）失敗必須記錄並寫入 `SyncLogs.ErrorMessage`。

---

## 3. 本機專案專屬 Harness（`.ecc/`）與 Antigravity 自動載入
- `.ecc/` 內已精選並在地化調整 62 個檔案（`agents/` 13、`skills/` 16、`rules/` 23、`commands/` 9、`README.md` 1）。
- 最高專案規則：`.ecc/rules/project/eccselection-mvc.md`（鎖定 MVC 結構與 `dotnet build` / `dotnet test` 指令）。
- **Antigravity 自動載入規則**：`AGENTS.md` 與 `.agents/rules/eccselection-workflow.md`（`always_on`），強制所有新對話採**「專責協調員監控 ＋ 專業 Agent 唯讀邊界隔離」**模式，完整執行 **7 步流程（嚴禁跳步）**：`SA 規格（SPEC_ECCSELECTION.md）→ 人類確認閘門（強制暫停）→ 分層實作（後端／前端）→ TDD 測試（tests/ECCSELECTION.Tests/）→ 審查與強制品質閘門（scripts/quality-gate.ps1）＋ 實機驗證（http://localhost:5109）→ 文件同步（DEVELOPMENT_STATUS.md）`。
- **強制品質閘門防堵（`scripts/quality-gate.ps1`）**：任何程式碼異動後必跑 `powershell -ExecutionPolicy Bypass -File scripts/quality-gate.ps1`（涵蓋 `dotnet build -warnaserror`、`dotnet format --verify-no-changes`、`dotnet test` 含覆蓋率、`npx ecc-agentshield scan`），並在最終回覆逐項附上 4 項實測結果；執行前若 `ECCSELECTION.Web` 正在背景執行需先停止以避免 `apphost.exe` 鎖檔。
- 本機開發啟動網址：`http://localhost:5109`（定義於 `src/ECCSELECTION.Web/Properties/launchSettings.json`）。

---

## 4. v1.3 – v1.4 關鍵決策與線上發佈狀態（2026-11-26）
- **協作規範偏好**：重大架構或規則變動前，須先與使用者討論對齊設計方向後再實作。
- **需求解析與指令自動產出（`RequirementAnalyzerService`）**：支援用途說明與需求文件上傳（`.md`/`.txt`/`.json`/`.yaml`/`.csv`/`.xml`），採「LLM 優先＋確定性非阻塞降級」自動推斷技術棧、關鍵字與工程 CLI 指令（`TargetEnvironment`、`BuildCommand`、`FormatCommand`、`TestCommand`、`SecurityScanCommand`）；UI 僅顯示直覺欄位，CLI 指令收納於進階可收合區。
- **收斂推薦與 Gemini 雙軌精選（`GeminiCurationService`）**：
  - `Compact` 模式嚴格收斂為最多 3 套 Agent、每套最多 **2 Skill / 2 Rule / 1 Command**；未入選達標項目列於「其他候選元件」供手動加勾，且每組必須顯示「適用角色」。
  - 支援 **Gemini API 自動精選**（金鑰本機存於 `.gitignore` 排除之 `appsettings.Development.local.json`，線上靜態版則存於瀏覽器 `localStorage`）及 **Chrome 網頁版 Gemini 接力模式**（複製 Prompt 開啟 `gemini.google.com` 並貼回 JSON 套用）。
- **防堵卡點組建與運作說明書（`HarnessBundleService`）**：
  - 單一目錄輸出（`All` 與 `ClaudeCode` 輸出至 `.claude/`，純 `Antigravity` 輸出至 `.ecc/`），不重複鏡像。
  - `Skill` 打包時透過 GitHub Trees API 一併下載 `skills/<name>/` 底下的附屬輔助檔（`references/`、`scripts/`、`examples/`、`resources/`）。
  - `.claude/settings.json` 透過 `permissions.deny` 阻擋敏感路徑（`ProtectedPaths`）與 `rm -rf`；`HARNESS_PLAYBOOK.md` 必須完整寫入 5 項防堵卡點狀態（規格先行卡點、品質閘門腳本、證據輸出契約、Git Pre-Commit 卡點、IDE 自動載入規則 & Hooks）。
- **線上簡易版與完整版發佈**：
  - 品牌名稱：**ECC Harness Studio**。
  - 線上靜態版倉庫：`https://github.com/devon119/ecc-harness-studio`（GitHub Pages 網址：`https://devon119.github.io/ecc-harness-studio/`），內含 `docs/data/catalog.json`（620 筆元件）及完整版一鍵安裝包（`docs/install-eccselection.ps1`、`.sh`、`docs/downloads/eccselection-full.zip`）。

---

## 5. v1.5 多代理協作治理與建議包內建規範（2026-11-26）
- **專責協調員 ＋ 7 種角色唯讀寫入邊界**：
  - 主 Agent 僅擔任專責協調員（拆解、派發、監控、驗收，不越權直接修改業務程式碼、測試或規格）。
  - 各專責子代理寫入邊界嚴格隔離：SA（僅於 `docs/specs/` 建立獨立規格檔，嚴禁累加修改 `SPEC_ECCSELECTION.md`）、後端（僅 `Services/`、`Models/`、`Data/`、`Program.cs`）、前端（僅 `Controllers/`、`Views/`、`wwwroot/`）、測試（僅 `tests/ECCSELECTION.Tests/`）、審查與驗證（全專案唯讀）、文件同步（僅 `DEVELOPMENT_STATUS.md`）。
- **SA 後人類確認閘門與嚴禁跳步**：SA / 規格產出後**必須暫停呈報摘要並取得人類明確確認**才可進入實作；每項需求須完整走完 7 步流程，禁止 AI 自行略過任何步驟。
- **建議包內建協作治理原則（`HarnessBundleService` v1.5）**：不新增額外開關，直接於匯出之 `AGENTS.md`、`CLAUDE.md`、`.agents/rules/workflow-guardrails.md` 與 `README_HARNESS.md`（永遠產出）寫入上述協調員邊界、人類確認閘門、7 步流程與新手操作指引。

---

## 6. v1.6 雙版本網站架構與發佈記憶（2026-11-26，永久記憶）
本專案（`https://github.com/devon119/ecc-harness-studio`）永遠維護**兩個版本的網站**，切換或發佈時嚴禁混淆或互相覆蓋：
1. **本機完整版（`main` 分支）**：
   - 技術棧：ASP.NET Core MVC（`.NET 10`）+ EF Core + SQLite，執行於 `http://localhost:5109`。
   - 功能：v1.6 全站 3D 圖示視覺化（零 `<table>`），包含 3D Dashboard（`/`）、ECC 知識庫瀏覽與人工編輯儲存（`/Catalog`、`/Catalog/Edit`）、GitHub 增量同步引擎與 3D 時間軸（`/Sync`）、推薦問券精靈（`/Wizard`、`/Wizard/Recommend`）與後端完整打包（`.zip`）。
2. **線上簡易版（`gh-pages` 分支，GitHub Pages）**：
   - 線上網址：`https://devon119.github.io/ecc-harness-studio/`（GitHub Pages 來源固定為 `gh-pages` 分支根目錄 `/`）。
   - 技術棧：純靜態前端（`index.html`、`app.js`、`css/icon3d.css`、`data/catalog.json`、`JSZip`），共用完整版 `icon3d.css`。
   - 功能：v1.6 3D Dashboard（`#dashboard`）、唯讀版 3D ECC 知識庫瀏覽與搜尋（`#catalog`）、3D 推薦問券與前端 `.zip` 打包（`#wizard`），並內附本機完整版一鍵安裝入口（`install-eccselection.ps1`、`install-eccselection.sh`、`downloads/eccselection-full.zip`）。
   - **發佈鐵律**：更新完整版時只推 `main`（並視需要透過 `git archive` 重新打包 `downloads/eccselection-full.zip` 更新至 `gh-pages`）；更新線上簡易版時只推 `gh-pages`，**絕對不可讓 `main` 原始碼覆蓋 GitHub Pages 的靜態入口**。

---

## 7. `ECCSELECTION.Mcp` 工作流程自動化工具箱（2026-11-26，已掛載）
- **專案與規格**：`tools/ECCSELECTION.Mcp/`（`.NET 10` Stdio MCP Server，納入 `ECCSELECTION.slnx` 與 `tests/ECCSELECTION.Tests/Mcp/`），完整規格見 `docs/specs/SPEC_20261126_ECCSELECTION_MCP.md`。
- **掛載設定**：已註冊於 `~/.gemini/config/mcp_config.json`（`eccselection` 指向 `tools/ECCSELECTION.Mcp/bin/Release/net10.0/ECCSELECTION.Mcp.exe`，`ECCSELECTION_ROOT=D:\T01_GIT\ECCSELECTION`），並於 Antigravity 中成功載入。
- **5 個已掛載 MCP Tools（應優先透過 `call_mcp_tool` 使用）**：
  1. `run_quality_gate`：自動停用鎖檔的 `ECCSELECTION.Web` 進程並執行 `scripts/quality-gate.ps1`，回傳 4 階段結構化結果。
  2. `sync_and_publish_lite`：預設 `dryRun=true`，使用 `git archive main` + 隔離 `git worktree` + `HEAD == gh-pages` 雙重鎖定推送 `gh-pages:gh-pages`，徹底防止誤蓋 `main`。
  3. `export_catalog_json`：以 `Mode=ReadOnly` 查詢本機 SQLite `EccComponents (IsActive = 1)` 匯出 `catalog.json`（預設 `writeFile=false`）。
  4. `create_spec_file`：依 `docs/specs/SPEC_<YYYYMMDD>_<TOPIC>.md` 建立獨立規格書骨架，硬編碼拒絕修改 `SPEC_ECCSELECTION.md`。
  5. `check_ui_contracts`：唯讀靜態掃描 `UI001`（`<table>`）、`CS001`（空 `catch`）、`SEC001`（Antiforgery）與 `UI002`（`innerHTML`）。
- **安全契約**：`LogToStandardErrorThreshold = LogLevel.Trace` 隔離 `stderr`/`stdout`、`WorkspaceGuard` 路徑遍歷防護、`ProcessRunner` 禁用 shell 拼接（`ArgumentList`）。若修改 `tools/ECCSELECTION.Mcp/` 原始碼，須重新建置 Release 版並重載 MCP Server。


---

## 7. v1.7 全專案稽核修復與 MCP 契約強化（2026-11-27）
- **`ECCSELECTION.Mcp`（`tools/ECCSELECTION.Mcp/`，註冊鍵名 `eccselection`）**：
  - `CatalogExportService` 必須以字串讀取 SQLite `EccComponents.ComponentType`（對應 `AppDbContext` `.HasConversion<string>()`，並向下相容 `"0"`–`"3"`），禁止以 `GetInt32` 讀取。
  - `UiContractCheckerService` 支援 `[AutoValidateAntiforgeryToken]`（大小寫不拘）與括號層數追蹤之跨多行屬性掃描。
- **統一 LLM Helper（`LlmClientHelper`）**：
  - `LlmEnrichmentService`、`RequirementAnalyzerService`、`GeminiCurationService` 共用 `LlmClientHelper`（集中 `StripCodeFence`、OpenAI `/chat/completions` 與原生 Gemini `generativelanguage.googleapis.com` + `x-goog-api-key` + `:generateContent` 支援），無效 `Endpoint` URI 安全降級不拋出 `UriFormatException`。
- **同步韌性與打包安全契約**：
  - `GitHubSyncService`：`catch` 區塊先 `ChangeTracker.Clear()` 並以 `CancellationToken.None` 寫入 `Failed` `SyncLog`；`TryFetchRawContentAsync` 捕捉非外部取消之 `TaskCanceledException` 降級為 `PartialSuccess`。
  - `HarnessBundleService`：`BuildSafeLocalPath` 淨化 `component.Name` 中的 `/`、`\` 與非法字元；僅對 `https://raw.githubusercontent.com` 請求附帶 `PersonalAccessToken`。
  - `RecommendationService`：`AdditionalCandidates` 與 `Groups` 統一依 `GetTypePriority` 排序。
- **MVC 分層與靜態版對齊**：
  - `WizardController` 不直接執行檔案 I/O 或組建預設推斷，統一委派 `GeminiCurationService` / `RequirementAnalyzerService`；`Wizard/Result.cshtml` `ExportMarkdown` 表單須保留 `ProjectPurpose`、`RequirementKeywords` 與 `AssemblyOptions.*` 隱藏欄位。
  - `main:docs/`（`index.html`、`app.js`、`css/icon3d.css`）已對齊 `gh-pages` v1.6 3D UI（零 `<table>`）。
  - 品質閘門基線：152 / 152 測試全數通過、AgentShield Grade A（100/100）、`check_ui_contracts` 54 檔 0 錯誤。

---

## 8. v1.8 Studio 三段式強化與自動化基線（2026-12-01）
1. **同步進度追蹤與逾期清理（Wave 1A）**：
   - `ISyncProgressTracker` / `SyncProgressTracker`（Singleton 記憶體追蹤）搭配 `GET /Sync/Status` 提供 `/Sync` 3D 即時進度輪詢（保留 `SyncController.Trigger` 同步 POST 表單相容性）。
   - `GitHubSyncService.CleanupStaleRunningLogsAsync` 於應用啟動（`Program.cs`）與每次同步前自動結案逾時超過 `GitHubSyncOptions.StaleRunningTimeoutMinutes`（預設 15 分鐘）且 `CompletedAt == null` 的 `Running` 紀錄為 `Failed`。
2. **LLM 透明化與單鍵診斷（Wave 2A）**：
   - `IGeminiCurationService.GetRuntimeStatus()` 與 `TestConnectionAsync()` 提供 `LlmRuntimeStatusViewModel`（`GeminiNative` / `OpenAiCompatible` / `DeterministicFallback`，`EndpointHost` 僅含 host+path，嚴禁外洩 `ApiKey`）與 `POST /Wizard/TestLlmConnection`（具 `[ValidateAntiForgeryToken]`）。
3. **Bundle Lint 靜態驗證（Wave 2B）**：
   - `IBundleLintService` / `BundleLintService` 於 `HarnessBundleService.BuildBundleZipAsync` 打包時驗證 `.claude/settings.json`（JSON + `permissions.deny`）、所有 `SKILL.md` YAML frontmatter（`name` / `description`）與 hooks 腳本，寫入 `BUNDLE_LINT_REPORT.json`（有異常時附 `BUNDLE_LINT_WARNINGS.txt`）。
4. **Preset 儲存與 Diff ＋ `BuiltInEcc` 擴充（Wave 2C）**：
   - `ProjectPreset`（`AppDbContext.ProjectPresets` + `Program.cs` 啟動冪等 `CREATE TABLE IF NOT EXISTS "ProjectPresets"` 相容既有 SQLite）、`IPresetService` / `PresetService`、`PresetsController`（`/Presets`、`/Presets/Diff`）依 `EccComponent.Path` 比對 `OnlyInPreset`、`OnlyInLatest`、`InBoth`。
   - `BuiltInEcc` 擴充 `.NET MVC`（3 筆）與 `Android Kotlin`（3 筆），連同 `Roblox`（13 筆）共 **19 筆**內建元件，由 `BuiltInEccSeeder` 冪等寫入並嚴格保護 `IsManuallyEdited == true`。
5. **跨分支鏡像、PowerShell 5.1 相容與 CI/CD（Wave 3）**：
   - `PagesSyncService` 與 `scripts/build-pages-bundle.ps1`（使用 PowerShell 5.1 相容的 `Get-NormalizedRelativePath`，不可用 .NET Core+ 專屬 `[System.IO.Path]::GetRelativePath`）自動校驗 `SKILL.md` frontmatter 並鏡像 `src/ECCSELECTION.Web/BuiltInEcc/` 至 `docs/builtin-ecc/`。
   - `.github/workflows/ci.yml` 對齊 `scripts/quality-gate.ps1` 並強制 `coverage.cobertura.xml` 行覆蓋率 `>= 70%`。
   - 品質閘門基線：**192 / 192** 測試通過（`Line = 77.29%`、`Branch = 46.4%`）、AgentShield **Grade A (100/100)**、`check_ui_contracts` 67 檔 0 錯誤、`catalog.json` 匯出 **639 筆**。
   - GitHub 發版紀錄：`main`（`05bfff4`）與 `gh-pages` 皆已同步更新。
