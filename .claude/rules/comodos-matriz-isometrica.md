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
- **Controle 100% no Mouse, Arte Blender 4.5 Lo-Fi & Telas 3D (`BasementRoomController`, `RoomFurnitureGrayboxBuilder`, `CannabisBudVisualBuilder`, `AlchemistAvatarView`, `LoFiMaterialPalette`, `BasementSliceSetup`):** cômodo inicial `8×6` expansível para `10×8` com **15 modelos `.fbx` Stylized Lo-Fi Diorama** gerados via Blender 4.5 (`Assets/_Game/Resources/Art/Models/`: 100% dos 13 móveis do Porão — Vaso, UV 4 hastes, Estante, Bancada, Cozinha de Comestíveis, Varal em A, Infusor, Cama, Geladeira Retrô, Sofá, TV Retrô c/ `TvScreenFace`, Filtro de Carvão e Rádio Lo-Fi — + Avatar articulado 6-partes + Food-Truck da Praça Noturna, com fallback limpo para graybox), Modo Construção (`B`) com **Comprar / Mover / Vender (`70%`)** + ghost fiel com seta indicando `InteractionCell`. Botões superiores alternam suavemente entre **Porão**, **Conveniência 24h (`C`)**, **`Ir ao Beco (V)`** e **Praça Noturna (`P`)**.
