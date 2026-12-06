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

- **Enquadramento Maquete (`IsometricCameraAndCutawayRules`):** `FOV 25°` teleobjetivo, `Pitch 40°`, `Yaw 45°` base com giros de `90°` (`Q/E` ou botões de canto), e `ComputeIdealRoomBoomMeters` calculando o zoom-out padrão (`19.06 m` no `8×6`, `23.60 m` no `10×8`, clamp até `34 m` no scroll). Paredes voltadas para a câmera abaixam suavemente até o rodapé usando `JogoIncremental/URP/IsometricCutawayLit` (`IsometricCutawayLit.shader`, 100% compatível com SRP Batcher).
- **Matriz de Posicionamento (`RoomGridRules`):** cômodos representados em células discretas `(X, Z)` (`1,0 m` piso, rotação `0°/90°/180°/270°`), separando camada de **Chão** (`Floor`), **Parede/Teto** (`WallMount` / `Ceiling`) e **Decoração/Tapete** (`Rug`). `TryResolveInteractionCell` resolve o acesso lateral bidirecional da `Bed` invertida em `(0, 5)` (`quarterTurns: 0`) e nenhum móvel bloqueia completamente a porta ou a célula de interação de outro móvel ativo.
- **Controle 100% no Mouse, Arte Blender 4.5 Lo-Fi & 5 Dioramas Externos (`BasementRoomController`, `RoomFurnitureGrayboxBuilder`, `CannabisBudVisualBuilder`, `AlchemistAvatarView`, `LoFiMaterialPalette`, `BasementSliceSetup`):** cômodo inicial `8×6` expansível para `10×8` com modelos `.fbx` Stylized Lo-Fi (`Assets/_Game/Resources/Art/Models/`: 13 móveis do Porão — Vaso, UV 4 hastes, Estante, Bancada, Cozinha de Comestíveis, Varal em A, Infusor, Cama, Geladeira Retrô, Sofá, TV Retrô c/ `TvScreenFace`, Filtro de Carvão e Rádio Lo-Fi — + `AvatarAlquimista_LoFi` V3 6-partes + `FoodTruck_LoFi` + 5 dioramas externos `BecoChuvoso_Diorama`, `Conveniencia24h_Diorama`, `PracaNoturna_Diorama`, `LojaMoveis_Diorama` e `PontoUnderground_Diorama`, com fallback limpo para graybox), Modo Construção (`B`) estilo *The Sims* com **Inventário / Mover / `Guardar` (`BuildToolMode.Store`) / Vender (`70%`)** + ghost fiel com seta indicando `InteractionCell`. Botões superiores alternam suavemente entre **Porão**, **Conveniência 24h (`C`)**, **Móveis (`M`)**, **Underground (`U`)**, **`Ir ao Beco (V)`** e **Praça Noturna (`P`)**.
