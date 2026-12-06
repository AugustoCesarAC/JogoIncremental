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
- **Dupla Camada Simultânea & Vaso 3D Oco (`MiniSceneModalStage`):** ao clicar numa estação, o boneco trabalha ao fundo enquanto o **Modal de Mini-Cena 3D** (`RenderTexture` isolado) abre em close-up. No vaso (`PotPlant` e `PotWater`), a malha procedural é oca por dentro (`ProceduralHollowPotOuter`/`Inner`) com câmeras elevadas (`49°` e `62°`): rasgar o saco arrastando o lacre (`StepDragTearBagTop`), virar terra com `A/D` (`StepSignedTiltInput`), clicar na tampa do potinho clássico de semente (`TryPopSeedVialCap`) e virar com `A/D` para a semente escorrer até a covinha central (`StepSeedVialTiltAndSlide`) antes de fechar as 3 terrinhas, seguido de **2 regas por ciclo** (`NeedsInitialWater` logo após plantar + `GrowingNeedWater` em `50%`) nos 3 anéis ocos 3D visíveis sobre a terra.
- **Passos Físicos, UV Obrigatória em Cima, Mesa 1:1 Estilo *Schedule I* e Escada de Notas (`MiniSceneScoreRules`, `StationMiniGameContract`, `BasementSliceRules`, `PotStationState`, `D..B -> A -> S -> S+`):** `PotStationState.TickGrowth` exige uma `UvGrowLamp` montada diretamente em cima da mesma célula `(X, Z)` (`HasDirectOverheadUvLamp`, `GridLayer.Ceiling`) para crescer. Cada colheita no Vaso Básico (teto `B`) rende `3` brotos (`HarvestPotToBuds`); `CuringRack` -> `A` e `TerpeneInfuser` (anel verde fixo + anel dourado pulsante + 3 lâmpadas de gota) -> `S` e `S+` refinam até 3 brotos por vez; na `PackingBench` (câmera frontal-elevada `26°` e saquinho Ziplock translúcido em V no berço metálico, usando `Ref_UrpLitTransparent`), os brotos orgânicos (`CannabisBudVisualBuilder`) ficam soltos no tapete à esquerda para arrastar **1 broto por embalagem** com queda natural por gravidade (`TryDropSingleBudIntoPouch`), fechar o ziplock e arrastar o pacote fechado (levando o broto visível atrás do plástico) para a bandeja lateral (`TryTossSealedPouchToSideTray`), gerando nova embalagem vazia. Clientes pedem quantidades variadas (`1` a `4` pacotes, `ComputeOrderRequiredPacks`), e o 1º Operador (`BasementWorldState`) automatiza o ciclo cedendo vez à estação ocupada pelo jogador.
- **Operadores e Background Determinístico:** cômodos automatizados rodam em `Game.Core` por *delta-time* limpo, sem exigir microgerenciamento de "babá" quando o jogador visita outro cômodo ou tela de venda.
