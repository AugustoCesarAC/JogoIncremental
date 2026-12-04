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
- **Controle 100% no Mouse & 2ª Tela de Venda (`BasementRoomController`, `AlchemistAvatarView`, `LoFiMaterialPalette`, `BasementSliceSetup`):** clicar num móvel interativo comanda o boneco até `InteractionCell`, aciona a pose contextual e abre o Modal 3D; clicar em `Ir ao Beco (V)` desliza suavemente a câmera para o diorama 3D do Beco Chuvoso (+30% de margem na entrega presencial).
