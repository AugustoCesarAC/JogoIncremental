---
paths:
  - "Assets/_Game/Scripts/Core/Foundation/Save*.cs"
  - "Assets/_Game/Scripts/Core/Progression/**"
  - "Assets/_Game/Scripts/Core/Economy/**"
  - "Assets/_Game/Scripts/Editor/Guards/**"
  - "Assets/_Game/Tests/EditMode/CoreFoundationTests.cs"
---

# Economia, Riscos Cozy e Prestígio (*O Grimório do Alquimista*)

- **Save Assíncrono Versionado (`SaveDataRules`, `SaveFlushRules`, `SaveWriteQueue`):** retrato JSON gerado em `< 2 ms` no quadro principal e gravado fora do thread principal com escrita atômica `.tmp -> .bak` (`SceneSaveGuard` impede janelas bloqueantes no Editor em modo automático).
- **3 Riscos Cozy de Equilíbrio (`CozyRiskRules`):** **Aroma (`Smell`)**, **Carga Elétrica (`Watts`)** e **Suspeita na Rua (`StreetHeat`)**. Equilibram layouts gananciosos exigindo filtros, disjuntores e rotação de telas de venda, gerando eventos leves (interfone do síndico, queda de disjuntor com mini-cena de religar, esfriamento de ponto) — **nunca** destruindo móveis do jogador.
- **Prestígio & 4 Talentos Fundadores (`GrimoirePrestigeRules`):** *"Queimar o Chip & Vender a Rede"* converte patrimônio (`$2.200+`) + receitas + VIPs em **Selos de Alquimia** permanentes para os 4 talentos fundadores (`master_hands.golden_zone`, `master_hands.alchemist_template`, `feng_shui.hidden_wiring`, `heirloom.vip_rolodex`), adicionando fitas cassete Lo-Fi físicas na estante do Porão (+8% payout por prestígio).
- **Necessidades Cozy, Conveniência 24h & Vida Ociosa (`PlayerNeedsAndLifeRules`, `ConvenienceCatalog`):** `Energia`, `Fome` e `Diversão` decaem suavemente sem Game Over (`No Fluxo` concede `+18%` velocidade). Lanches comprados na **Conveniência 24h (`C`)** abastecem a **Geladeira**; **Cama** recupera Energia e **Sofá + TV** recupera Diversão. Sem cliques do jogador, o boneco vive sua própria rotina ociosa (lanche, cochilo, TV, rádio, chuva na janela) sem jamais trabalhar pela produção.
