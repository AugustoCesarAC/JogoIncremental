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
- **3 Riscos Cozy de Equilíbrio (`CozyRiskRules`):** **Aroma (`Smell`)**, **Carga Elétrica (`Watts`)** e **Suspeita na Rua (`StreetHeat`)**. Equilibram layouts gananciosos exigindo filtros, disjuntores e rotação de telas de venda, gerando eventos leves (interfone do síndico, queda de disjuntor com mini-cena de religar, esfriamento de ponto) — **nunca** destruindo móveis do jogador.
- **Prestígio & 4 Talentos Fundadores (`GrimoirePrestigeRules`):** *"Queimar o Chip & Vender a Rede"* converte patrimônio (`$2.200+`) + receitas + VIPs em **Selos de Alquimia** permanentes para os 4 talentos fundadores (`master_hands.golden_zone`, `master_hands.alchemist_template`, `feng_shui.hidden_wiring`, `heirloom.vip_rolodex`), adicionando fitas cassete Lo-Fi físicas na estante do Porão (+8% payout por prestígio).
- **Necessidades Cozy, Conveniência 24h & Vida Ociosa (`PlayerNeedsAndLifeRules`, `ConvenienceCatalog`):** `Energia`, `Fome` e `Diversão` decaem suavemente sem Game Over (`No Fluxo` concede `+18%` velocidade). Lanches comprados na **Conveniência 24h (`C`)** abastecem a **Geladeira**; **Cama** recupera Energia (com opção `Dormir até a Noite`) e **Sofá + TV** recupera Diversão. Sem cliques do jogador, o boneco vive sua própria rotina ociosa (lanche, cochilo, TV, rádio, chuva na janela) sem jamais trabalhar pela produção.
- **Ciclo Contínuo Cozy, Síndico, Praça Noturna, Negociação no Celular, Save v2 & Áudio Flow Music (`DayCycleAndBillsRules`, `LandlordAndPlazaRules`, `PhoneDealRules`, `GameSaveRules`, `BasementSaveService`, `LoFiAudioController`):** ciclo contínuo `~6 min/dia` (`Entardecer -> Noite Chuvosa -> Madrugada -> Amanhecer`) com contas suaves (zero Game Over); Interfone do Síndico (`PayTip`, `OfferSample`, `PauseCultivation`) quando Aroma > 80%; 2ª tela 3D **Praça Noturna (`P`, `+45%` à noite)** alternando com o Beco; contra-propostas (`+10%`/`+20%` ou `+1` pacote) e recusa de pedidos via `PhoneDealRules`; persistência atômica `slot1.json` em `GameSaveRules` v2 (migrando v1→v2 e preservando `StorageCategory.General` + `OwnedFurniture`, desligada em `-ai-playtest`); e 3 fitas Lo-Fi instrumentais + chuva + 11 SFX do Google Flow Music (`Lyria 3.5`).
