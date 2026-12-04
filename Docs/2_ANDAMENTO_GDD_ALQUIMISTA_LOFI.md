# Alquimista Urbano Lo-Fi — Documento de Design Vivo (GDD)

> **Status:** `2_ANDAMENTO` (Decisões iniciais fechadas em 04/12/2026)
> **Gênero:** Gerenciamento Cozy Isométrico 3D + Mini-Cenas Táteis + Automação & Prestígio ("Incremental, *pero no mucho*")
> **Modo:** 100% Singleplayer
> **Controles:** 100% jogável só no mouse nos cômodos/construção; mini-cenas aceitam teclas opcionais e o Celular/HUD conta com atalhos rápidos de teclado (`Tab`, `B`, `1–4`, `Q/E`, `Espaço`).
> **Estética & Lore:** *Alquimista Urbano Lo-Fi* — clima noturno chuvoso, neon quente, batidas lo-fi/jazz-hop no rádio do porão, cultivo e alquimia artesanal clandestina para clientes peculiares da cidade.

---

## 1. Diretriz Inegociável: "O Brinquedo de 30 Segundos" Primeiro

Aprendizado central trazido do `_BaseEstudio` (*Assalto Manager* e *V8 Vendetta*):
- **Proibido expandir horizontalmente** (4 imóveis, 30 talentos, 15 máquinas) antes de **1 único Porão (`6×6`)** estar imediatamente delicioso, responsivo e relaxante nos primeiros **2 minutos de playtest humano**.
- As camadas de **Prestígio, Árvore de Talentos, Riscos e Novos Mundos** já nascem desenhadas aqui e previstas nos contratos puros de `Game.Core`, mas entram em ondas enxutas **depois** que o loop *Comprar no Grid -> Clicar no Vaso -> Boneco Agachar no Fundo + Modal Tátil 3D na Frente -> Vender no Celular -> Contratar 1º Operador* estiver viciante na mão.

---

## 2. O Core Loop em Duas Camadas Simultâneas

### Camada A — O Cômodo Vivo (Visão Isométrica Maquete `FOV 25°` + Cutaway URP)
- O jogador enxerga seu cômodo como um diorama *The Sims* aconchegante, com paredes externas recortadas suavemente (`IsometricCutawayLit`) e rotação em passos de `90°` (`Q/E` ou botões de canto).
- **Jogável 100% no Mouse:** clicar num móvel interativo (vaso, bancada, secador, caixa de entrega, disjuntor) manda o boneco do jogador caminhar pelo `NavMesh` até o ponto frontal do objeto e iniciar uma animação contextual (*agachar mexendo na terra, podar folhas, pesar pacotes na bancada*), usando `Animation Rigging` (`TwoBoneIK` / `MultiAim`) para alinhar mãos e olhar a qualquer altura de móvel.

### Camada B — O Modal de Mini-Cena 3D Tátil (Em Close-Up)
- Ao clicar na estação, abre-se um **Modal 3D interativo** (deslocado de forma ergonômica para que o jogador continue vendo seu boneco trabalhando ao fundo!).
- **Exemplos do Ciclo Inicial (Erva Artesanal no Porão):**
  1. **Preparar Substrato:** puxar a tesoura na linha pontilhada do saco de terra → inclinar o saco (`MeasureStep`) despejando a terra preta até a faixa verde/dourada do vaso.
  2. **Semear & Regar:** afundar a semente com o dedo (`ClickStep`) → inclinar o regador mantendo o fluxo na umidade ideal.
  3. **Poda Artesanal (*Trimming*):** cortar os ramos maduros girando o vaso (`360°`). **Regra de Teto por Estações:** a flor recém-colhida do Vaso Básico tem **teto máximo `Nota B`** (`D -> C -> B`), incentivando refinar a safra nas estações seguintes (**Varal de Cura** sobe o teto para **`A`**, e **Infusor de Terpenos / Insumos Especiais** sobem para **`S`** e **`S+`** — cada estação com seu próprio mini-game pontuado!).
  4. **Pesagem & Embalagem:** colocar no funil da bancada, fechar o *ziplock* selado (também pontuado!) e enviar à cesta de vendas.

---

## 3. Matriz Estilo *The Sims* & Sinergias Espaciais

- Grade de posicionamento (`1,0 m` para móveis principais e sub-grade `0,5 m` para itens de parede/bancada), rotação em `90°` no clique direito ou `R`, e checagem instantânea de caminho livre (`NavMesh`) para que nenhum vaso ou estante tranque o corredor dos Operadores.
- **Sinergias Visuais Claras (Sem planilhas escondidas):**
  - **Luminária UV / LED:** projeta um halo quente `2×2` ou `3×3` acelerando o crescimento dos vasos abaixo.
  - **Ventilador / Exaustor c/ Filtro de Carvão:** limpa o cheiro numa área e evita perda de qualidade por umidade excessiva.
  - **Irrigador / Bomba Hidro:** liga mangueirinhas (`Splines`) aos vasos vizinhos, pulando a etapa manual de rega.
  - **Estante de Insumos colada na Bancada:** reduz pela metade a caminhada dos Operadores.
  - **Conforto Lo-Fi (*Vibe* do Cômodo):** rádio cassete, máquina de expresso, tapete felpudo, sofá velho, pôsteres e neon aumentam o humor e a velocidade de trabalho no cômodo.

---

## 4. Celular, Telas Externas de Venda e Operadores

1. **Celular (Canto inferior direito — clique ou `Tab`):**
   - **Mensagens (* Rede Noturna*):** clientes com retrato, rotina e gostos próprios (*insônia, foco criativo, festa de sexta*). Começa com encomendas avulsas e evolui para **Assinaturas Recorrentes**.
   - **Catálogo Subterrâneo:** compra sementes, insumos, equipamentos de matriz e decoração (chegam em caixas na porta do cômodo).
   - **Equipe:** contrata e configura Operadores (*Botânico*, *Alquimista de Bancada*, *Embalador*, *Entregador Noturno*).
   - **Mapa de Imóveis & Pontos:** alterna instantaneamente entre o Porão, novos imóveis e as **Telas 3D de Venda**.
2. **Telas 3D de Venda:**
   - **Janelinha do Porão / Beco Chuvoso:** entregas iniciais discretas sob a luz amarela do poste.
   - **Praça Noturna / Food-Truck:** clientes esperando no banco da praça enquanto a chuva cai.
   - **Fachadas Híbridas (Frente Legal + Fundos Clandestinos):** *Cafeteria Lo-Fi*, *Botânica & Terrários* ou *Loja de Vinil* — clientes compram itens normais e retiram encomendas especiais no balcão.

---

## 5. Riscos Equilibrados ("Tensão Cozy Lo-Fi, Zero Destruição Frustrante")

Para impedir estratégias preguiçosas (como entupir o porão de 30 lâmpadas sem ventilação ou aceitar qualquer comprador suspeito) **sem estragar o clima relaxante**, o jogo usa **3 Riscos Sistêmicos de Equilíbrio**:

| Vetor de Risco | O que causa o desequilíbrio? | Como o jogador equilibra no Grid / Gameplay? | Consequência se ignorar (Sem Game Over!) |
| :--- | :--- | :--- | :--- |
| **1. Aroma / Cheiro (`Smell`)** | Muitos vasos florindo ou forno de comestíveis ligado sem filtragem suficiente. | Posicionar **Exaustores, Filtros de Carvão, Incensos** e vedar a porta do porão. | **Síndico / Vizinho Bate no Interfone:** exige conversa no celular, pausa temporária ou "agrado" (café/amostra/gorjeta) para não chamar fiscal. |
| **2. Carga Elétrica (`Watts`)** | Excesso de lâmpadas de alta potência, estufas e prensas no mesmo circuito antigo. | Instalar **Quadro de Disjuntores N2, Baterias** ou lâmpadas LED econômicas. | **Queda de Chave (*Apagão Cozy*):** as luzes apagam (fica só o brilho da chuva na janela) e o crescimento pausa até fazer a mini-cena rápida de religar o disjuntor/fusível. |
| **3. Suspeita na Rua (`Heat Suave`)** | Repetir entregas seguidas no mesmo beco ou vender para perfis "Suspeitos" sem checagem. | Alternar telas de venda, usar embalagens seladas a vácuo (`Zero Odor`) e abrir Fachadas. | **Ponto "Quente" / Multa de Vistoria:** aquele ponto de venda esfria por meio turno (forçando variar a rota) ou confisca **apenas a sacola em trânsito** — **nunca** destrói os móveis do seu cômodo! |

---

## 6. Expansão de Mundos (Sem Abandonar os Antigos)

1. **Porão Inicial (Reforma em 3 Estágios):** `5×5` → derruba parede de madeira para `8×6` (libera **Cozinha de Comestíveis Artesanais**: brownies, balas de goma, manteigas infusionadas) → abre sala da caldeira `10×8`.
2. **Loft Chuvoso no Centro:** foco em **Micologia & Microdoses** (terrários bioluminescentes, controle de umidade, chás e cápsulas).
3. **Estufa de Vidro nos Trilhos:** foco em **Hibridização Genética & Extratos Puros** (cruza sementes raras que podem ser enviadas de volta para o Porão plantar em escala!).
4. **Laboratório Subterrâneo de Sintéticos Gourmet:** vidraria de precisão, destilação cromática e prensas de cristal/pastilhas para festas VIP.
- *Simulação Determinística em Background (`Game.Core`):* cômodos antigos com Operadores contratados rodam por matemática limpa de *delta-time* sem pesar CPU/GPU e sem exigir "babá".

---

## 7. Sistema de Prestígio & Árvore de Talentos ("O Grimório do Alquimista")

Para dar profundidade de longo prazo de um verdadeiro incremental — mantendo o tato artesanal — o Prestígio tem sentido narrativo e mecânico real:

### A Fantasia do Prestígio: *"Queimar o Chip & Mudar de Codinome"*
Quando o jogador atinge um patamar alto de fortuna e reputação (ex.: completar o *Grande Pedido do Solstício* ou atingir o Nível de Lenda local), o Dossiê da Cidade esquenta. O jogador pode escolher **Vender a Rede Atual para um Sindicato Aliado**, embolsar **Selos de Alquimia** (calculados sobre *Patrimônio Total + Receitas Descobertas + Clientes VIP Fidelizados*) e recomeçar numa nova temporada chuvosa com seu **Grimório de Receitas** e suas **Fitas Cassete Lo-Fi** na estante!

### Os 4 Ramos da Árvore de Talentos Permanente (*Grimório*)

1. **Ramo I — Mãos de Mestre (Mini-Cenas & Qualidade):**
   - *Zona Dourada:* amplia a faixa ideal nos medidores táteis (`+25%`) e adiciona um miolo dourado que gera produtos **Dupla Assinatura (`2x` valor)**.
   - *Gabarito do Alquimista (Ponte Manual -> Automação!):* sempre que você tirar **Nota S (`>= 95%`)** manualmente numa receita, seus Operadores aprendem o seu toque e passam a produzir naquela qualidade máxima!
   - *Preparo em Lote:* permite cortar/despejar/embalar `2x` a `3x` vasos de uma vez na mesma mini-cena.
2. **Ramo II — Feng Shui Subterrâneo (Matriz *The Sims* & Espaço):**
   - *Pé-Direito Livre:* libera suportes de parede/teto compactos (economizando quadrados de chão).
   - *Acústica Lo-Fi:* dobra o bônus de velocidade/moral dos itens de decoração aconchegante nos Operadores.
   - *Fiação & Hidráulica Oculta:* reduz o consumo de `Watts` em `-25%` e amplia o raio de lâmpadas e irrigadores em `+1` célula.
3. **Ramo III — Sombra & Vizinhança (Operadores & Riscos):**
   - *Operadores Polivalentes:* funcionários já nascem com `+1` função na rotina e caminham `+30%` mais rápido.
   - *Brisa Neutra:* reduz passivamente o Cheiro (`Smell`) e a Suspeita (`Heat`) de todas as entregas.
   - *Lábia Noturna:* destrava respostas especiais no Celular que convertem visitas do Síndico em novos clientes fiéis!
4. **Ramo IV — Sementes de Herança (*Heirloom* & Mercado):**
   - *Cápsula de Herança:* leva **1 cepa/receita avançada** descoberta na run anterior para já plantar desde o minuto 1 no Porão novo.
   - * Agenda Criptografada:* clientes VIP mantêm parte das estrelas de fidelidade entre runs e fazem encomendas especiais de alto valor.
   - *Coleção de Fitas Lo-Fi:* cada Prestígio adiciona uma fita/troféu físico real na estante do Porão com trilha nova e multiplicador global suave.

---

## 8. Roteiro Enxuto de Implementação (Ondas)

- **Marco 0 (Hoje):** Fundação `_BaseEstudio` (`Game.Core`, `Game.Runtime`, `Game.Editor`, `Game.Tests.EditMode`), pacotes oficiais da Unity instalados, localização `strings.csv` (`PT-BR`, `EN`, `ES`), câmera isométrica `Cutaway` e repositório Git sincronizado.
- **Marco 1 — "O Brinquedo de 30 Segundos" (Porão Tátil):**
  - Cômodo do Porão `6×6` em graybox maquete com chuva/luz quente + Matriz de posicionamento no mouse.
  - Boneco andando ao clique e agachando no vaso + Modal 3D tátil (cortar saco de terra, despejar terra, plantar, regar, colher/embalar).
  - Celular (`Tab`/clique) com primeiros pedidos + 1º Operador automatizando o vaso.
  - **Parada obrigatória para Playtest Humano.**
- **Marco 2 — Sinergias de Grid, Riscos Cozy (Cheiro/Watts) & Tela Externa do Beco.**
- **Marco 3 — Reforma do Porão (Comestíveis) + 1ª Camada do Grimório (Prestígio) + Arte Blender Herói.**
