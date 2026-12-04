---
paths:
  - "Assets/_Game/Resources/Localization/**"
  - "Assets/_Game/Scripts/Core/Foundation/LocalizationCsvValidatorRules.cs"
  - "Assets/_Game/Scripts/Runtime/Boot/Loc.cs"
  - "Assets/_Game/Scripts/Runtime/Boot/LocalizedTree.cs"
  - "Assets/_Game/Scripts/Runtime/UI/**"
  - "Assets/_Game/UI/**"
  - "Assets/_Game/Tests/EditMode/LocalizationTests.cs"
---

# UI Toolkit, Celular e Localização Estrita

- **UI Toolkit Exclusivo:** HUD enxuta, Celular no canto (`Tab` ou clique no mouse), Modo Construção (`B` ou botão) e Telas de Venda construídas em UI Toolkit (`UXML`/`USS`).
- **Zero String Hardcoded (`LocalizationCsvValidatorRules`, `Loc`, `LocalizedTree`):** `Assets/_Game/Resources/Localization/strings.csv` mantém paridade estrita RFC-4180 em 4 idiomas (`pt-BR`, `en`, `es`, `zh-Hans`), sem BOM UTF-8, auditada por `LocalizationTests` no `testes_core.py`.
