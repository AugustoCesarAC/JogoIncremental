# JogoIncremental (Alquimista Urbano Lo-Fi) — Regras Universais (`CLAUDE.md`)

> **Engine & Stack:** Unity `6000.4.0f1` + URP `17.4.0` + Input System + AI Navigation + Cinemachine `3.1.7` + Animation Rigging `1.4.1` + glTFast `6.20.0` + Splines `2.8.3` + UI Toolkit.
> **Modo & Controles:** 100% Singleplayer. Jogável 100% no mouse nos cômodos/matriz *The Sims* e no Beco Chuvoso; mini-cenas aceitam teclas opcionais e HUD/Celular/Grimório têm atalhos rápidos (`Tab`, `B`, `V`, `G`, `Q/E`, `Espaço`).
> **Namespaces:** `JogoIncremental.Core` (C# 100% puro, `noEngineReferences: true`) e `JogoIncremental` / `JogoIncremental.Editor` / `JogoIncremental.Tests`.
> **Marco Atual:** **Marco 0 (`_BaseEstudio`) -> Marco 1 Completo ("O Brinquedo de 30 Segundos" no Porão Lo-Fi `6×6` + Escada `D..B -> A -> S -> S+` com precisão `>= 95%` + 2ª Tela 3D Beco Chuvoso + Grimório de Prestígio + IA Playtester Evolutiva de 20 Mecânicas)**. Fontes da verdade: `Docs/2_ANDAMENTO_GDD_ALQUIMISTA_LOFI.md` e `Docs/2_ANDAMENTO_MINICENAS_ESTACOES_ARQUITETURA.md`.
> **Acervo Base:** Sincronizado com `C:\ProjetoGame\_BaseEstudio` via `Docs/BASE_ESTUDIO_SYNC.json`.

---

## 0. Governança de Modelos — Carbon × Neon (Regra do Criador)

- **Carbon (Dono Obrigatório de Arquitetura, Arte e Mini-Games):**
  - **Arquitetura:** contratos `Game.Core` / `Game.Runtime`, desenho de sistemas, máquinas de estado e revisão arquitetural final.
  - **Questão Artística & UI Visual:** direção estética *Alquimista Urbano Lo-Fi*, modelagem/validação Blender 4.5, blocagem graybox espacial, shaders URP (`IsometricCutawayLit`) e layout visual de HUD/Celular em UI Toolkit.
  - **Mini-Games Especiais das Estações:** desenho tátil, etapas físicas, curvas de resposta/sacudida (*Shake Boost*), câmera do Modal 3D, partículas/foley e pontuação `C..S` (`Docs/2_ANDAMENTO_MINICENAS_ESTACOES_ARQUITETURA.md`).
- **Neon (Implementação de Código):**
  - Escrita e evolução do código C# (`Core`, `Runtime`, `Editor`, `Testes EditMode`), localização (`strings.csv`), compilação (`checar.py`) e baterias de testes (`testes_core.py`) seguindo **estritamente** os contratos e especificações já fechados pelo Carbon.

---

## 1. Regras de Ouro (Invioláveis)

1. **"O Brinquedo de 30 Segundos" primeiro:** Proibido expandir horizontalmente (múltiplos imóveis, dezenas de máquinas ou árvores gigantes) antes de **1 único Porão (`6×6`)** com Matriz + Boneco ao fundo + Modal de Mini-Cena 3D + Celular + 1º Operador estar delicioso na mão em playtest humano.
2. **Sistemas próprios e `Core` 100% puro:** Toda matemática de matriz/grid, câmera isométrica cutaway, mini-cenas, notas de qualidade, operadores, economia, 3 riscos cozy e árvore de prestígio reside em `Assets/_Game/Scripts/Core/` (`Game.Core.asmdef` com `"noEngineReferences": true`, ZERO `UnityEngine`). Tudo compila e roda em segundos via `python -I Tools/Claude/testes_core.py`.
3. **Bug corrigido = teste automatizado novo:** Toda correção de bug exige um teste em `Assets/_Game/Tests/EditMode/` que falharia antes da correção.
4. **Ciclo explícito sem singletons soltos:** Inicialização determinística via `Bootstrap` (`Assets/_Game/Scripts/Runtime/Boot/Bootstrap.cs`), orquestrando `Loc` e `SaveWriteQueue`.
5. **Localização 100% desde o Dia 1 (`PT-BR`, `EN`, `ES`, `zh-Hans`):** Zero string visível ao jogador hardcoded em C#, UXML ou dados. Tudo passa por `Assets/_Game/Resources/Localization/strings.csv` via `Loc.Get`, `Loc.Format`, `Loc.Money` e `LocalizedTree` (`#chave`), validado por `LocalizationTests`.
6. **Graybox primeiro, arte vestida por cima:** Valide matriz, escala, câmera `FOV 25°`, *cutaway* de paredes e `NavMesh` em graybox modular antes de vestir modelos `.glb` PBR 2K do Blender 4.5.
7. **Orquestração paralela + trava da Unity:** Frentes independentes têm donos exclusivos de arquivo; apenas `operador-unity` opera o Editor da Unity via MCP/CLI, coordenado por `Tools/Claude/trava.py`. Cenas nunca abrem modal bloqueante em modo automático (`SceneSaveGuard.SaveModifiedScenes`).
8. **Docs com prioridade no nome:** `0_PERGUNTA_`, `1_PENDENTE_`, `2_ANDAMENTO_`, `3_FINALIZADO_` em `Docs/`, gerenciados com `python -I Tools/Claude/status_doc.py`.

---

## 2. Comandos Rápidos (Sem Abrir a Unity)

- **Testes unitários puros (`Game.Core` + `LocalizationTests`):**
  `python -I Tools/Claude/testes_core.py [filtro]`
- **Compilação rápida incremental (`Core -> Runtime -> Editor -> Testes`):**
  `python -I Tools/Claude/checar.py [core|runtime|editor|testes] [--avisos]`
- **Conferir `CLAUDE.md` e fichas `.claude/rules/`:**
  `python -I Tools/Claude/conferir_regras.py [--diff]`
- **Trava do Editor Unity:**
  `python -I Tools/Claude/trava.py ver | pegar <dono> | soltar <dono>`
- **Build Standalone Offline + Bateria Silenciosa da IA Playtester (5 Personas / 20 Mecânicas):**
  `python -I Tools/Claude/rodar_ia_playtester.py --build --duracao 50 --time-scale 4.0`

---

## 3. Estrutura Essencial do Projeto

```text
Assets/_Game/
  Scenes/                                # Boot.unity -> PoraoMarco1.unity
  Resources/Localization/strings.csv     # Tabela PT-BR, EN, ES, zh-Hans (UTF-8 sem BOM)
  Shaders/IsometricCutawayLit.shader     # Paredes maquete Cutaway URP 17 SRP-Batcher
  Scripts/
    Core/                                # Game.Core.asmdef (JogoIncremental.Core, zero UnityEngine)
      Foundation/                        # LocalizationCsvValidatorRules, SaveFlushRules, SaveWriteQueue, SaveDataRules
      Camera/                            # IsometricCameraAndCutawayRules, PlanarPrimitives
      Grid/                              # RoomGridRules (matriz The Sims, rotação 90°, paredes, adjacência)
      MiniScenes/                        # MiniSceneScoreRules, StationMiniGameContract (7 gestos táteis Carbon)
      Production/                        # BasementSliceRules (catálogo, vasos, cura B->A, infusão S/S+, pedidos, operador)
      Progression/                       # CozyRiskRules (Cheiro/Watts/Suspeita) + GrimoirePrestigeRules (D..S+, Selos)
      AiTester/                          # AiAlchemistPlaytesterRules, AiEvolutionAndFunRules (5 Personas, 20 mecânicas, anti-regressão)
    Runtime/                             # Game.Runtime.asmdef (JogoIncremental)
      Boot/                              # Bootstrap, Loc, LocalizedTree, AutomatedAudioMuteGuard
      Room/                              # BasementRoomController (Porão 6x6 + Beco Chuvoso 3D + Grimório), AlchemistAvatarView, LoFiMaterialPalette
      MiniScenes/                        # MiniSceneModalStage (palco 3D isolado dos 7 mini-games táteis)
      UI/                                # BasementHudController (HUD Lo-Fi + Modal + Grimório + Celular)
      AiTester/                          # AiAlchemistRuntimePilot (piloto autônomo em background + tour visual)
    Editor/                              # Game.Editor.asmdef (JogoIncremental.Editor)
      Guards/                            # SceneSaveGuard
      Setup/                             # BasementSliceSetup, GameBuild (Standalone + McpOutOfPlayerBuild)
  Tests/EditMode/                        # Game.Tests.EditMode.asmdef (LocalizationTests, CoreFoundationTests, BasementSliceRulesTests, AiAlchemistPlaytesterTests)
Docs/                                    # 2_ANDAMENTO_GDD_ALQUIMISTA_LOFI.md + 2_ANDAMENTO_MINICENAS_ESTACOES_ARQUITETURA.md + BASE_ESTUDIO_SYNC.json
Tools/Claude/                            # checar.py, testes_core.py, conferir_regras.py, status_doc.py, trava.py, rodar_ia_playtester.py
```

---

## 4. Fichas por Área (`.claude/rules/`)

- `.claude/rules/comodos-matriz-isometrica.md` — Câmera isométrica maquete (`FOV 25°`, `IsometricCameraAndCutawayRules`), shader `IsometricCutawayLit`, construção em matriz estilo *The Sims* (`RoomGridRules`), sinergias espaciais e caminhada do boneco no mouse.
- `.claude/rules/minicenas-producao-operadores.md` — Dupla camada (boneco ao fundo + Modal 3D tátil na frente), escada de qualidade `D..B -> A -> S -> S+` (`BasementSliceRules`) e automação por Operadores.
- `.claude/rules/economia-riscos-prestigio.md` — Save versionado (`SaveDataRules`, `SaveWriteQueue`), 3 riscos cozy de equilíbrio (`CozyRiskRules`), expansão de mundos e Prestígio + Árvore do Grimório (`GrimoirePrestigeRules`).
- `.claude/rules/ui-celular-localizacao.md` — UI Toolkit, Celular (`Tab`/clique), atalhos opcionais e localização estrita em 4 idiomas (`LocalizationCsvValidatorRules`, `Loc`, `LocalizedTree`).
- `.claude/rules/qualidade-ia-playtester-build.md` — Build standalone sem Unity aberta (`GameBuild`), guarda de áudio mudo (`AutomatedAudioMuteGuard`) e IA Playtester evolutiva de 5 Personas (`AiAlchemistPlaytesterRules`, `rodar_ia_playtester.py`).
