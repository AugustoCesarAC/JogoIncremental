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

- **UI Toolkit Exclusivo — Domínio Carbon (`BasementHudController`, `UiIconRegistry`, `UXML` / `USS` ou árvore em C#):** HUD minimalista de 3 linhas (Linha 1: Caixa, Reputação `Rep X/100` c/ selo dourado no teto, Relógio Contínuo + botão `1×/2×`, Risco e navegação `Móveis (M)`, `Underground (U)`, `Praça (P)` e `Menu (Esc)`; Linha 2: 5 barras minimalistas `Energia`, `Fome`, `Diversão`, `Cheiro` c/ `Xd/3d` + botão rápido Incenso e `Watts` c/ pulso amarelo `80–100%` + banners contextuais de tutorial `30%`/margem `20%`/boleto; Linha 3: 4 pílulas clicáveis `Insumos / Em Processo / Prontos` + `Estante Geral` com `atual/máx` + pílula de teto `E → S+` e ícones PNG via `UiIconRegistry`, incluindo os 7 novos itens de automação e `GetCollectibleIcon` dos 6 Colecionáveis `★5`), Celular estilo *Schedule I* (`Tab`, `ALQ-OS` grade `4×2` sem operários: `Mensagens`, `Clientes ★5 & Troféus`, `Boletos & Bicos 0W`, `Lojas`, `Underground`, `Engenhocas IN/OUT`, `Grimório Contínuo` e `Mapa & Rádio`), Loja de Móveis (`M`, com requisitos `Rep` + insumos não-sementes), Ponto Underground (`U`, contato `Kael` + desconto `-15%` com `GeneticVial`), Overlay de Pausa (`Esc`), **Grimório Contínuo (`G`)** com 6 Upgrades Globais `Mk.1/Mk.2/Mk.3` + seção NG+ bloqueada até `Rep 100`, Modal 3D e Modo Construção estilo *The Sims* (`B`: Inventário / Mover / `Guardar` / Vender `70%` + cartões com badges `xN` + dica de portas `IN`/`OUT` + Reforma `10×8`) são **sempre desenhados pelo Carbon**. **PROIBIDO** usar faixa lateral esquerda (`borderLeftWidth` colorido / `border-left` accent stripe típico de clichê de IA) em cards! Usar cartões de jogo limpos com cantos arredondados (`borderRadius`), contorno uniforme fino (`1px` sutil), pílulas/badges de nota no cabeçalho e separadores horizontais discretos.
- **Zero String Hardcoded (`LocalizationCsvValidatorRules`, `Loc`, `LocalizedTree`):** `Assets/_Game/Resources/Localization/strings.csv` mantém paridade estrita RFC-4180 em 4 idiomas (`pt-BR`, `en`, `es`, `zh-Hans`), sem BOM UTF-8, auditada por `LocalizationTests` no `testes_core.py`.
