# Arquitetura & Catálogo dos Mini-Games Especiais das Estações (Domínio Carbon)

> **Status:** `2_ANDAMENTO` (Especificação de Arquitetura, Game Feel & Arte assinada pelo **Carbon** — 04/12/2026)
> **Referências Estudadas:** Estações físicas do *Schedule I* (`PourableSoil`, `SowSeedTask`, `PourOntoTargetTask`, `HarvestPlant`, `PackageProductTask`, `UseBrickPress`, `InocculateGrainBagTask`, `UseChemistryStationTask`, `FinalizeLabOven`) + Motor `MiniScene` pontuado do *Loud Money* (`_BaseEstudio`).
> **Regra de Execução:** **Carbon** é dono da arquitetura, arte e desenho tátil de cada mini-game; **Neon** implementa o código C# seguindo estritamente os contratos abaixo (100% código próprio em `JogoIncremental.Core` / `JogoIncremental`).

---

## 1. Por Que os Nossos Mini-Games Serão Especiais? (Os 4 Pilares Táteis)

1. **Zero "Segure E por 3 Segundos":** Toda estação é um **brinquedo físico 3D** de 6 a 15 segundos onde o jogador rasga, inclina, chacoalha, destampa, cobre montinhos de terra, borrifa, mexe com colher, prensa ou quebra placas cristalizadas.
2. **Palco Duplo Sincronizado (Isométrico + Modal 3D Limpo):**
   - **No Cômodo Isométrico (`FOV 25°`):** ao clicar num vaso ou bancada, o boneco caminha sozinho até a frente do móvel (`InteractionCell`), agacha/apoia as mãos via `Animation Rigging` e reage fisicamente a cada etapa concluída.
   - **No Modal 3D (`MiniSceneModalStage`):** abre uma janela elegante (ocupando ~55% da tela, deslocada levemente para deixar o boneco visível trabalhando atrás!) renderizando um **palco 3D isolado em `RenderTexture` com MSAA e iluminação quente de bancada**. Isso elimina 100% de bugs de parede bloqueando a câmera!
3. **Física ASMR + *Shake Boost* + Micro-Recompensa de Precisão (`Nota C..S`):**
   - Diferente do *Schedule I* (onde despejar terra é só encher de `0` a `100%` sem nota), aqui cada gesto tem uma **sutileza gostosa de dominar** (ex.: não derramar terra pra fora do vaso, acertar o anel úmido na rega, deslizar o *ziplock* sem travar).
   - Fazer bem gera **Nota Artesanal (`Padrão -> Prata -> Ouro -> Assinatura S`)**, que valoriza o lote E alimenta o talento **Gabarito do Alquimista** (seus Operadores aprendem a sua maior nota manual!).
4. **Jogável no Mouse + Teclas Ágeis Opcionais:**
   - Todo mini-game funciona 100% no mouse (arrastar, segurar, roda do mouse/botão direito para inclinar), mas oferece **atalhos táteis deliciosos** (`A/D` para girar o vaso na poda, `Espaço` para bater o martelo/alavanca, `Esc` para fechar o modal).

---

## 2. Arquitetura Técnica para Implementação (`Core` Puro × `Runtime` Unity)

```mermaid
flowchart LR
    subgraph Core["Game.Core (Puro, 0 UnityEngine)"]
        Contract["StationMiniGameContract\n(Steps,Gestures,ScoreWeights)"]
        Rules["MiniSceneGestureRules\n• SnipTearState\n• TiltPourWithShakeState\n• SeedCoverState\n• BullseyePourState\n• TrimAndZipState"]
        Grade["GrimoirePrestigeRules\n(Nota 0..1 -> Standard..SignatureS)"]
    end

    subgraph Runtime["Game.Runtime (Casca Unity 6)"]
        Room["RoomInteractionDirector\n(Clique no Grid -> NavMesh + IK Boneco)"]
        Stage["MiniSceneModalStage\n(Câmera dedicada -> RenderTexture UI Toolkit)"]
        Actors["Props 3D + Partículas + Foley\n(Saco articulado, Tubinho, Regador, Tesoura)"]
    end

    Room -->|"Abre Estação"| Stage
    Stage -->|"Raio do Mouse no Modal + Teclas"| Rules
    Rules -->|"Progresso, Ângulo, Vazão, Impactos"| Actors
    Rules -->|"Concluiu Passo"| Room
    Rules -->|"Nota Final"| Grade
```

### Primitivas Universais de Gesto (`MiniSceneGestureKind` em `Game.Core`)
Em vez de programar cada estação do zero de forma acoplada, **todas** as estações do jogo são compostas por **7 gestos físicos reutilizáveis**:

| # | Gesto Físico (`Core`) | Como Funciona na Mão do Jogador | Onde Brilha no Jogo |
| :-: | :--- | :--- | :--- |
| **1** | **`SegmentedSnipTear`** | A borda superior do saco tem `3–4` ossos/abas em fila. Passar a tesoura/cursor clicado rasga aba por aba (*snip-snip-snip!*) abrindo o pacote. | Saco de Terra, Pacote de Adubo, Embalagem de Grãos. |
| **2** | **`TiltAndShakePour`** | Arrasta o recipiente sobre a boca do vaso e inclina (`botão direito / scroll / puxar p/ lado`). **Chacoalhar verticalmente no mouse dá *Shake Boost* (`+60%` vazão)** com partículas densas! | Despejar Terra, Aditivos Líquidos, Reagentes no Béquer, Massa no Molde. |
| **3** | **`PopDropAndCover`** | **a)** Puxa a rolha do frasco (*pop!*); **b)** inclina o tubinho até a semente quicar na covinha; **c)** clica nos `3` montinhos de terra (`SoilChunks`) para cobrir a semente. | Semear no Vaso (Marco 1!). |
| **4** | **`MovingBullseyePour`** | Enquanto inclina o regador, um anel suave aparece em `2–3` pontos secos da superfície da terra; manter o jorro d'água dentro do anel escurece a terra e sobe a nota. | Regador Manual, Calda de Nutrientes, Glacê/Calda nos Comestíveis. |
| **5** | **`TurntableTrim`** | Gira a planta 360° (`A/D` ou arrastar lateral) e clica/passa a tesoura nos topetes maduros (e opcionalmente limpa folhinhas secas para bônus `Assinatura S`). | Colheita & Poda Artesanal no Porão e Estufa. |
| **6** | **`FunnelPackAndZip`** | Solta os brotos pelo funil dentro do saquinho *ziplock* (ou pote com tampa de giro), puxa o cursor do fecho da esquerda para a direita (*ziiip!*) e desliza para a bandeja de saída. | Bancada de Embalagem Mk1 e Mk2. |
| **7** | **`LeverPressAndShatter`** | Puxar alavanca mecânica pesada até o fim do curso (Prensa de Tijolo / Seringa de Esporos) ou desferir `3` batidas com velocidade mínima no ponto marcado (Quebrar placa cristalina no Forno). | Prensa Compactadora, Micologia (Seringa), Química & Forno de Cristais. |

---

## 3. Catálogo de Estações por Mundo (Roadmap de Mini-Games)

### Mundo 1 — O Porão Chuvoso (*O Brinquedo de 30 Segundos* = Estações 1 e 2!)
1. **Vaso de Cultivo (`Station_ClayPot` — Marco 1 Obrigatório):**
   - *Mini-Cena A (Preparo & Plantio):* `SegmentedSnipTear` (cortar topo do saco) → `TiltAndShakePour` (virar saco e sacudir p/ terra cair) → `PopDropAndCover` (tirar rolha do tubinho, soltar semente, fechar 3 montinhos de terra).
   - *Mini-Cena B (Rega):* `MovingBullseyePour` (regar 2 alvos secos na terra vendo o solo escurecer).
   - *Mini-Cena C (Colheita):* `TurntableTrim` (girar vaso e cortar 4 ramos maduros na tesoura).
2. **Bancada de Embalagem (`Station_PackingBench` — Marco 1 Obrigatório):**
   - *Mini-Cena:* `FunnelPackAndZip` (colocar brotos no saquinho *ziplock*, fechar o trilho deslizante e carimbar/jogar na cesta).
3. **Quadro de Disjuntores (`Station_BreakerBox` — Marco 2, Risco Cozy de Watts):**
   - *Mini-Cena Rápida (4s):* abrir portinha metálica → desencaixar fusível queimado fumegando → encaixar novo → subir chave geral `CLACK!` reacendendo o neon quente do porão.
4. **Fogãozinho de Comestíveis (`Station_EdiblesStove` — Reforma do Porão, Marco 3):**
   - *Mini-Cena:* derreter manteiga verde mexendo a colher em ritmo suave sem deixar espumar → despejar nas forminhas de silicone.

### Mundos Seguintes (Pós-Validação Humana do Porão)
- **Mundo 2 — Loft Noturno (Micologia):** Estação de Inoculação (`Remover tampa da agulha -> Inserir no saco -> Empurrar êmbolo`) + Terrário Úmido (`Borrifador de névoa` nos aglomerados + colheita delicada na base).
- **Mundo 3 — Estufa dos Trilhos (Genética & Extratos):** Mesa de Polinização Cruzada (pincel fino coletando pólen entre 2 matrizes) + Prensa Térmica *Rosin* (`Alavanca de pressão + controle de calor dourado` escorrendo óleo âmbar).
- **Mundo 4 — Lab Subterrâneo (Química & Cristais):** Estação de Vidraria (`Despejar reagentes -> Mexer com bastão de vidro -> Regular chama no termômetro`) + Forno de Cristalização (`Puxar bandeja de arame -> 3 marteladas físicas` estilhaçando a placa em cristais puros).
