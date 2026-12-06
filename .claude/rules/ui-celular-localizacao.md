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

- **UI Toolkit Exclusivo — Domínio Carbon (`BasementHudController`, `UiIconRegistry`, `UXML` / `USS` ou árvore em C#):** HUD minimalista de 3 linhas (Linha 1: Caixa, Relógio Contínuo, Risco e navegação incluindo `Móveis (M)`, `Underground (U)`, `Praça (P)` e `Menu (Esc)`; Linha 2: Necessidades + Humor; Linha 3: 4 pílulas minimalistas clicáveis (`Insumos / Em Processo / Prontos` + `Estante Geral`) com ícones PNG via `UiIconRegistry` — Google Flow + renders 3D — e `atual/máx` abrindo Popover detalhado sem bypass inline de compra de sementes), Celular estilo *Schedule I* (`Tab`, `ALQ-OS` com grade `4×2` de 8 apps, Interfone do Síndico, contra-proposta/recusa em Mensagens, Cepas e Praça `+45%`), Loja de Móveis (`M`, compra p/ inventário), Ponto Underground (`U`, contato inicial ativo `Kael`), Chat com o Operador, Overlay de Pausa (`Esc`), Grimório (`G`), Modal 3D e Modo Construção estilo *The Sims* (`B`: Inventário / Mover / `Guardar` / Vender `70%` + faixa horizontal de cartões com ícones 3D e badges `xN` + Reforma `10×8`) são **sempre desenhados pelo Carbon**. **PROIBIDO** usar faixa lateral esquerda (`borderLeftWidth` colorido / `border-left` accent stripe típico de clichê de IA) em cards! Usar cartões de jogo limpos com cantos arredondados (`borderRadius`), contorno uniforme fino (`1px` sutil), pílulas/badges de nota no cabeçalho e separadores horizontais discretos.
- **Zero String Hardcoded (`LocalizationCsvValidatorRules`, `Loc`, `LocalizedTree`):** `Assets/_Game/Resources/Localization/strings.csv` mantém paridade estrita RFC-4180 em 4 idiomas (`pt-BR`, `en`, `es`, `zh-Hans`), sem BOM UTF-8, auditada por `LocalizationTests` no `testes_core.py`.
