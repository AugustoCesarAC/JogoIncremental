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

- **UI Toolkit Exclusivo — Domínio Carbon (`BasementHudController`, `UXML` / `USS` ou árvore em C#):** HUD, Celular (`Tab`), Grimório (`G`), Modal 3D e Modo Construção (`B`) são **sempre desenhados pelo Carbon**. **PROIBIDO** usar faixa lateral esquerda (`borderLeftWidth` colorido / `border-left` accent stripe típico de clichê de IA) em cards! Usar cartões de jogo limpos com cantos arredondados (`borderRadius`), contorno uniforme fino (`1px` sutil), pílulas/badges de nota no cabeçalho e separadores horizontais discretos.
- **Zero String Hardcoded (`LocalizationCsvValidatorRules`, `Loc`, `LocalizedTree`):** `Assets/_Game/Resources/Localization/strings.csv` mantém paridade estrita RFC-4180 em 4 idiomas (`pt-BR`, `en`, `es`, `zh-Hans`), sem BOM UTF-8, auditada por `LocalizationTests` no `testes_core.py`.
