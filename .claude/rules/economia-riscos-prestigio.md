---
paths:
  - "Assets/_Game/Scripts/Core/Foundation/Save*.cs"
  - "Assets/_Game/Scripts/Core/Persistence/**"
  - "Assets/_Game/Scripts/Core/Progression/**"
  - "Assets/_Game/Scripts/Core/Economy/**"
  - "Assets/_Game/Scripts/Core/Risks/**"
  - "Assets/_Game/Scripts/Runtime/Persistence/**"
  - "Assets/_Game/Scripts/Runtime/Audio/**"
  - "Assets/_Game/Scripts/Editor/Guards/**"
  - "Assets/_Game/Tests/EditMode/CoreFoundationTests.cs"
  - "Assets/_Game/Tests/EditMode/Marco3RulesTests.cs"
---

# Economia, Riscos Cozy e Prestígio (*O Grimório do Alquimista*)

- **Save Assíncrono Versionado (`SaveDataRules`, `SaveFlushRules`, `SaveWriteQueue`):** retrato JSON gerado em `< 2 ms` no quadro principal e gravado fora do thread principal com escrita atômica `.tmp -> .bak` (`SceneSaveGuard` impede janelas bloqueantes no Editor em modo automático).
- **3 Riscos Cozy de Equilíbrio (`CozyRiskRules`):** **Aroma (`Smell` / `SmellTier`: tutorial em `30%`, névoa e contagem de 3 dias em `50%` → `-10% Rep` + multa `$45`, interfone e `-50% Rep` em `75%`, trava de vendas no Beco em `90%` até `< 60%`)**, **Carga Elétrica (`Watts` por região com base `600W` até `1000W` no Porão, alerta amarelo `IsLowPowerMargin` com `<= 20%` livre e apagão `> 100%`)** e **Suspeita na Rua (`StreetHeat`)**. **Nunca** gera Game Over nem destrói móveis do jogador.
- **Grimório Contínuo, Upgrades Globais `Mk.1/Mk.2/Mk.3` & Clientes `★1..★5` (`GrimoirePrestigeRules`, `AutomationAndUpgradesRules`):** substitui o antigo reset forçado aos `$2.200+` por **Upgrades Globais retroativos** por categoria (`Pots`, `UvLamps`, `Exhaust`, `InfusionAndPacking`, `Automation`, `BreakerPanel`) pagos com `$ + Rep` (com teto **`Rep Cap 100`** no Porão preparando o Mapa `2` Adega de Cogumelos e **NG+ opcional** só após `Rep 100`), mantendo compatibilidade com os 4 talentos fundadores (`master_hands.golden_zone`, `master_hands.alchemist_template`, `feng_shui.hidden_wiring`, `heirloom.vip_rolodex`). Fidelidade `★1..★5` dos 5 clientes (`Maya`, `Leo`, `Clarice`, `ChefBruno`, `Sombra`) destrava **6 Colecionáveis 3D Permanentes** (`VinylGolden`, `VintageLantern`, `MasterKey`, `CopperSpatula`, `GeneticVial` e bônus de conjunto `NeighborhoodLegendPlaque`) com buffs reais.
- **Necessidades Cozy, Conveniência 24h & Vida Ociosa (`PlayerNeedsAndLifeRules`, `ConvenienceCatalog`):** `Energia`, `Fome` e `Diversão` decaem suavemente sem Game Over (`No Fluxo` concede `+18%` velocidade). Lanches comprados na **Conveniência 24h (`C`)** abastecem a **Geladeira**; **Cama** recupera Energia (com opção `Dormir até a Noite`) e **Sofá + TV** recupera Diversão. Sem cliques do jogador, o boneco vive sua própria rotina ociosa (lanche, cochilo, TV, rádio, chuva na janela) sem jamais trabalhar pela produção.
- **Ciclo Contínuo Cozy (`7 min/dia`, antes `~6 min/dia`, `1×/2×`), Boleto Semanal Unificado, Anti-Softlock Sem Energia, Save v3 & Áudio Flow Music (`DayCycleAndBillsRules`, `LandlordAndPlazaRules`, `PhoneDealRules`, `GameSaveRules`, `BasementSaveService`, `LoFiAudioController`):** ciclo contínuo `420s/dia` (`Entardecer -> Noite Chuvosa -> Madrugada -> Amanhecer`) com `WeeklyBillState` (aviso Dia 6, boleto unificado Energia + Condomínio + multas de Cheiro no Dia 7, corte suave de energia no Dia 9, quitação parcial/total via `TryPayWeeklyBill`), **4 válvulas anti-softlock sem energia** (3 Bicos Rápidos `OddJobKind` `0W` no celular, embalagem manual, vaso na luz do basculante `0W`/`E`, quitação parcial); Interfone do Síndico (`PayTip`, `OfferSample`, `PauseCultivation`); **Praça Noturna (`P`, `+45%` à noite)**; contra-propostas (`+10%`/`+20%`) e recusa via `PhoneDealRules`; persistência atômica `slot1.json` em `GameSaveRules` **v3** (migrando v1/v2→v3: deslocamento `+1` de `CraftGrade` para `E=0`, reembolso de operários antigos em `$180` + `1 conveyor_straight`, preservando `StorageCategory.General`, `OwnedFurniture`, Upgrades, Colecionáveis e Boleto, desligada em `-ai-playtest`); e 3 fitas Lo-Fi instrumentais + chuva + 11 SFX do Google Flow Music (`Lyria 3.5`).
