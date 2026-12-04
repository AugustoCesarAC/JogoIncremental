---
paths:
  - "Assets/_Game/Scripts/Core/MiniScenes/**"
  - "Assets/_Game/Scripts/Core/Production/**"
  - "Assets/_Game/Scripts/Runtime/MiniScenes/**"
  - "Assets/_Game/Scripts/Runtime/Production/**"
  - "Assets/_Game/Tests/EditMode/CoreFoundationTests.cs"
  - "Assets/_Game/Tests/EditMode/BasementSliceRulesTests.cs"
---

# Mini-Cenas 3D em Modal, Produção e Operadores

- **Domínio Carbon (Arquitetura & Game Feel) × Neon (Código):** todo mini-game de estação segue `Docs/2_ANDAMENTO_MINICENAS_ESTACOES_ARQUITETURA.md` e os 7 gestos universais de `StationMiniGameContract` (`SegmentedSnipTear`, `TiltAndShakePour` com *Shake Boost*, `PopDropAndCover`, `MovingBullseyePour`, `TurntableTrim`, `FunnelPackAndZip`, `LeverPressAndShatter`).
- **Dupla Camada Simultânea:** ao clicar numa estação (vaso, bancada, secador, disjuntor), o boneco anda e trabalha ao fundo no cômodo isométrico enquanto o **Modal de Mini-Cena 3D** (`RenderTexture` isolado) abre em close-up tátil na frente (aceitando mouse + teclas de atalho opcionais).
- **Passos Físicos e Escada de Notas (`MiniSceneScoreRules`, `StationMiniGameContract`, `BasementSliceRules`, `D..B -> A -> S -> S+`):** o cultivo cru no Vaso Básico (`PotStationState`) tem teto máximo `B`; estações adicionais (`CuringRack` -> `A`, `TerpeneInfuser` -> `S` e `S+`, `PackingBench`) e a entrega discreta no Beco (`AlleyHandoff`) possuem mini-games próprios em `MiniSceneModalStage` (7 modos). O 1º Operador (`BasementWorldState`) automatiza o ciclo cedendo vez à estação ocupada pelo jogador.
- **Operadores e Background Determinístico:** cômodos automatizados rodam em `Game.Core` por *delta-time* limpo, sem exigir microgerenciamento de "babá" quando o jogador visita outro cômodo ou tela de venda.
