# .github 資料夾正確用法說明

## 📋 關於 .github 資料夾

`.github` 資料夾是 GitHub 的特殊目錄，用於存放 **GitHub 特定功能** 的配置檔案。

## 🎯 正確用途

### ✅ 應該放在 .github/ 的檔案

#### 1. copilot-instructions.md ⭐ (GitHub Copilot專用)

**檔名必須是：** `copilot-instructions.md` (不能是其他名字)

**用途：** 告訴 GitHub Copilot 關於專案的上下文、編碼規範、設計模式

**為什麼重要：**
- GitHub Copilot 會自動讀取這個檔案
- 影響 Copilot 的程式碼建議品質
- 確保 Copilot 理解專案特殊設計（如本專案的 Channel pattern）

**範例內容：**
```markdown
# GitHub Copilot Instructions

## Project Context
- 專案用途
- 核心技術
- 設計模式

## Coding Guidelines
- 編碼規範
- 禁止事項
- 最佳實踐

## Architecture
- 架構說明
- 關鍵組件
```

#### 2. workflows/ (GitHub Actions)

```
.github/
└── workflows/
    ├── ci.yml           # 持續整合
    ├── deploy.yml       # 部署流程
    └── test.yml         # 測試流程
```

#### 3. ISSUE_TEMPLATE/ (Issue 模板)

```
.github/
└── ISSUE_TEMPLATE/
    ├── bug_report.md
    ├── feature_request.md
    └── config.yml
```

#### 4. 其他 GitHub 特定檔案

- `PULL_REQUEST_TEMPLATE.md` - PR 模板
- `CODEOWNERS` - 程式碼擁有者
- `dependabot.yml` - Dependabot 設定
- `FUNDING.yml` - 贊助資訊
- `SECURITY.md` - 安全政策

---

### ❌ 不應該放在 .github/ 的檔案

以下檔案應該放在 `docs/` 資料夾：

- ❌ `instructions.md` (使用說明) → 應該在 `docs/`
- ❌ `architecture.md` (架構說明) → 應該在 `docs/`
- ❌ `api-reference.md` (API文件) → 應該在 `docs/`
- ❌ `guide.md` (開發指南) → 應該在 `docs/`

**例外：** 只有 `copilot-instructions.md` 這個特殊檔案應該在 `.github/`

---

## 📁 本專案的 .github 結構

### websocket-demo/.github/

```
websocket-demo/.github/
├── copilot-instructions.md      ✅ Copilot專用（正確）
├── architecture-analysis.md     ⚠️ 應該移到 docs/
├── instructions.md              ⚠️ 應該移到 docs/
├── mq-integration-design.md     ⚠️ 應該移到 docs/
└── multi-endpoint-guide.md      ⚠️ 應該移到 docs/
```

### multi-websocket-demo/.github/

```
multi-websocket-demo/.github/
└── copilot-instructions.md      ✅ Copilot專用（正確）
```

**建議：** `websocket-demo` 應該將其他 `.md` 檔案移到 `docs/` 資料夾。

---

## 🔍 copilot-instructions.md 檔名規則

### ✅ 正確的檔名（Copilot 會讀取）

- `copilot-instructions.md` ✅ (推薦)
- `.github/copilot-instructions.md` ✅ (完整路徑)

### ❌ 錯誤的檔名（Copilot 不會讀取）

- `instructions.md` ❌
- `copilot.md` ❌
- `github-copilot.md` ❌
- `COPILOT-INSTRUCTIONS.md` ❌ (大小寫敏感)

### 📍 位置要求

**必須放在：** 專案根目錄的 `.github/` 資料夾內

```
✅ project-root/.github/copilot-instructions.md  (正確)
❌ project-root/copilot-instructions.md          (錯誤)
❌ project-root/docs/copilot-instructions.md     (錯誤)
❌ project-root/.github/docs/copilot-instructions.md (錯誤)
```

---

## 📝 copilot-instructions.md 內容建議

### 必備章節

1. **Project Context** - 專案背景和用途
2. **Technologies** - 使用的技術棧
3. **Architecture** - 架構和設計模式
4. **Coding Guidelines** - 編碼規範
5. **Important Notes** - 重要注意事項

### 範例結構

```markdown
# GitHub Copilot Instructions for [Project Name]

## Project Context
簡短說明專案用途和目標

## Technologies
- .NET 9.0
- ASP.NET Core
- System.Threading.Channels

## Architecture
### Design Patterns
1. Producer-Consumer Pattern
2. ...

## Coding Guidelines

### Do's ✅
- Always use Channel for buffering
- ...

### Don'ts ❌
- Don't use List + While Loop
- ...

## Important Notes
- 關鍵設計決策
- 效能考量
- 限制和已知問題

## Preferences for Code Generation
Copilot 產生程式碼時應遵循的偏好
```

---

## 🎯 兩個專案的 copilot-instructions.md 差異

### websocket-demo (基礎版)

**重點：**
- 簡單的 WebSocket Server-Client 通訊
- 直接廣播，無 Channel
- 適合學習基礎概念

**關鍵指示給 Copilot：**
- Keep it simple
- Direct broadcast pattern
- Timer-based message generation

### multi-websocket-demo (進階版)

**重點：**
- Message Queue + WebSocket 整合
- 使用 Channel 替代 List + While Loop
- Producer-Consumer pattern
- 適合生產環境

**關鍵指示給 Copilot：**
- Always prefer Channel over List
- Event-driven architecture
- Bounded Channel with DropOldest
- BackgroundService pattern

---

## ✨ 最佳實踐總結

### .github/ 資料夾應該：

1. ✅ **只放 GitHub 特定功能的檔案**
2. ✅ **一定要有 `copilot-instructions.md`** (如果使用 Copilot)
3. ✅ **workflow 檔案放在 `workflows/` 子目錄**
4. ✅ **Issue/PR 模板使用專用資料夾**

### docs/ 資料夾應該：

1. ✅ **放所有專案文件**
2. ✅ **架構說明、API 文件、使用指南**
3. ✅ **教學和範例**
4. ✅ **故障排除指南**

### 根目錄應該：

1. ✅ **README.md** - 專案首頁
2. ✅ **LICENSE** - 授權條款
3. ✅ **CHANGELOG.md** - 變更記錄（如有）
4. ✅ **.gitignore** - Git 忽略規則

---

## 🔗 參考資源

- [GitHub Copilot Documentation](https://docs.github.com/en/copilot)
- [GitHub Community Guidelines](https://docs.github.com/en/communities)
- [.github folder conventions](https://docs.github.com/en/communities/setting-up-your-project-for-healthy-contributions)

---

## 總結

**關鍵重點：**

1. ⭐ **`copilot-instructions.md` 檔名固定，不能改**
2. ⭐ **必須放在 `.github/` 資料夾根目錄**
3. ⭐ **GitHub Copilot 會自動讀取這個檔案**
4. ⭐ **其他專案文件應該放在 `docs/` 而不是 `.github/`**

遵循這些規則可以讓 GitHub Copilot 更好地理解你的專案！
