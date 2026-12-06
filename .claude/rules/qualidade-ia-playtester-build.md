---
paths:
  - "Assets/_Game/Scripts/Core/AiTester/**"
  - "Assets/_Game/Scripts/Runtime/Boot/AutomatedAudioMuteGuard.cs"
  - "Assets/_Game/Scripts/Runtime/AiTester/**"
  - "Assets/_Game/Scripts/Editor/Setup/GameBuild.cs"
  - "Assets/_Game/Tests/EditMode/AiAlchemistPlaytesterTests.cs"
  - "Tools/Claude/rodar_ia_playtester.py"
---

# Qualidade, Build Standalone em Mudo e IA Playtester Evolutiva

- **Build Standalone Sem Unity Aberta (`GameBuild`, `McpOutOfPlayerBuild`, `AiTesterBuildRules`):** `rodar_ia_playtester.py --build` fecha o Editor de forma limpa e gera `Builds/AiTester/JogoIncremental_AiTester.exe` via `-batchmode -nographics -quit`, injetando `ALQUIMISTA_AI_TESTER` e `UNITY_MCP_EXCLUDE_FROM_COMPILATION` apenas por `extraScriptingDefines` e filtrando as DLLs NuGet do MCP fora do Player.
- **Execução 100% Muda em Background (`AutomatedRunAudioRules`, `AutomatedAudioMuteGuard`):** qualquer sessão com `-batchmode`, `-nographics`, `-ai-mute 1`, `-mute` ou `-ai-persona` trava `AudioListener.volume = 0f` desde `BeforeSceneLoad`.
- **5 Personas & Auditoria Evolutiva de 20 Mecânicas (`AiAlchemistPlaytesterRules`, `AiEvolutionAndFunRules`, `AiAlchemistRuntimePilot`, `AiMechanicCatalog`):** `Novato`, `Artesao` (`E..B -> A -> S -> S+`), `Magnata` (Automação Tier 1 + Upgrades Globais + Colecionáveis `★5`), `Ganancioso` (Watts/Cheiro/Incenso/Disjuntor) e `Caotico` (fuzzing de grid/modal/bicos/boletos), mais entregas no Beco (`AlleyHandoff`), Score de Saúde/Ritmo 30s (`0–100`), detecção de regressão contra `LogsJogo/AiPlaytester/historico_evolucao_ia.jsonl` e tour visual (`--visual-tour`, cobrindo Porão com `Estante Geral` em overflow, Loja de Móveis `03d_loja_moveis.png`, Ponto Underground `03e_ponto_underground.png`, Modo Construção c/ inventário `03f_modo_construcao_inventario.png`, Celular *Schedule I* `04b_celular_schedule1_pedidos.png` e Onda 5 Automação/Colecionáveis `05_onda5_automacao_colecionaveis.png`).
