---
paths:
  - "Assets/_Game/Scripts/Core/MiniScenes/**"
  - "Assets/_Game/Scripts/Core/Production/**"
  - "Assets/_Game/Scripts/Runtime/MiniScenes/**"
  - "Assets/_Game/Scripts/Runtime/Production/**"
  - "Assets/_Game/Tests/EditMode/CoreFoundationTests.cs"
---

# Mini-Cenas 3D em Modal, Produção e Operadores

- **Dupla Camada Simultânea:** ao clicar numa estação (vaso, bancada, secador, disjuntor), o boneco anda e trabalha ao fundo no cômodo isométrico enquanto o **Modal de Mini-Cena 3D** abre em close-up tátil na frente (aceitando mouse + teclas de atalho opcionais).
- **Passos Físicos e Notas (`MiniSceneScoreRules`, `C..S`):** cada etapa manual (cortar saco, inclinar e despejar substrato na faixa verde/dourada, plantar, regar, podar e selar pacote) pontua precisão sem pressa punitiva. Tirar **Nota S (`>= 95%`)** com o talento *Gabarito do Alquimista* grava aquela qualidade máxima para os Operadores contratados!
- **Operadores e Background Determinístico:** cômodos automatizados rodam em `Game.Core` por *delta-time* limpo, sem exigir microgerenciamento de "babá" quando o jogador visita outro cômodo ou tela de venda.
