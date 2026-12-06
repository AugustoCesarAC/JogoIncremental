---
paths:
  - "Assets/_Game/Scripts/Core/Camera/**"
  - "Assets/_Game/Scripts/Core/Grid/**"
  - "Assets/_Game/Scripts/Runtime/Camera/**"
  - "Assets/_Game/Scripts/Runtime/Room/**"
  - "Assets/_Game/Scripts/Editor/Setup/BasementSliceSetup.cs"
  - "Assets/_Game/Shaders/**"
  - "Assets/_Game/Tests/EditMode/CoreFoundationTests.cs"
---

# Cômodos, Matriz Estilo *The Sims* e Câmera Isométrica

- **Enquadramento Maquete (`IsometricCameraAndCutawayRules`):** `FOV 25°` teleobjetivo, `Pitch 40°`, `Yaw 45°` base com giros de `90°` (`Q/E` ou botões de canto). Paredes voltadas para a câmera abaixam suavemente até o rodapé usando `JogoIncremental/URP/IsometricCutawayLit` (`IsometricCutawayLit.shader`, 100% compatível com SRP Batcher).
- **Matriz de Posicionamento (`RoomGridRules`):** cômodos representados em células discretas `(X, Z)` (`1,0 m` piso, rotação `0°/90°/180°/270°`), separando camada de **Chão** (`Floor`), **Parede/Teto** (`WallMount` / `Ceiling`) e **Decoração/Tapete** (`Rug`). Nenhum móvel bloqueia completamente a porta ou a célula de interação frontal de outro móvel ativo.
- **Controle 100% no Mouse, Graybox Detalhado & Telas 3D (`BasementRoomController`, `RoomFurnitureGrayboxBuilder`, `CannabisBudVisualBuilder`, `AlchemistAvatarView`, `LoFiMaterialPalette`, `BasementSliceSetup`):** cômodo inicial `8×6` com móveis compostos detalhados (Luminária UV em pórtico de 4 hastes nos cantos sobre o vaso em `GridLayer.Ceiling`, planta com folhas palmeadas e colas orgânicas com pistilos alaranjados, cama, geladeira, sofá, TV com tela ativa, varal em A com ramos pendurados, infusor com cúpula e 3 frascos, bancada, filtro e rádio) + ghost fiel da silhueta no Modo Construção (`B`) com seta indicando `InteractionCell`. Botões superiores alternam suavemente entre **Porão**, **Conveniência 24h (`C`)** e **`Ir ao Beco (V)`**.
