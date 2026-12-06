using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using JogoIncremental.Core;
using NUnit.Framework;

namespace JogoIncremental.Tests
{
    /// <summary>
    /// Testes independentes de aceitação caixa-preta (Wave 4 / Marco 4, R1-R8).
    /// Zero dependência de UnityEngine para rodar tanto em testes_core.py quanto no TestRunner da Unity.
    /// </summary>
    [TestFixture]
    public class Wave4AcceptanceTests
    {
        static readonly byte[] PngMagicHeader = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        static readonly string[] ExpectedLanguages = { "pt-BR", "en", "es", "zh-Hans" };

        static readonly string[] Required42PngIcons =
        {
            // 13 furniture 3D renders
            "icon_pot_clay.png",
            "icon_grow_lamp_uv.png",
            "icon_curing_rack.png",
            "icon_terpene_infuser.png",
            "icon_packing_bench.png",
            "icon_carbon_filter.png",
            "icon_lofi_radio.png",
            "icon_fridge.png",
            "icon_bed.png",
            "icon_sofa.png",
            "icon_tv_stand.png",
            "icon_storage_shelf.png",
            "icon_edibles_kitchen.png",
            // 12 Google Flow phone apps (8 core + 4 bonus)
            "icon_app_orders.png",
            "icon_app_products.png",
            "icon_app_shops.png",
            "icon_app_underground.png",
            "icon_app_crew.png",
            "icon_app_map.png",
            "icon_app_grimoire.png",
            "icon_app_radio.png",
            "icon_app_chat.png",
            "icon_app_reputation.png",
            "icon_app_catalog.png",
            "icon_app_mail.png",
            // 6 Google Flow categories & items
            "icon_cat_inputs.png",
            "icon_cat_in_progress.png",
            "icon_cat_ready.png",
            "icon_cat_general_shelf.png",
            "icon_product_brownie.png",
            "icon_seed_vial.png",
            // 11 Blender 3D product & primary input renders
            "icon_prod_flower_brisa.png",
            "icon_prod_flower_nevoa.png",
            "icon_prod_flower_ambar.png",
            "icon_prod_brownie.png",
            "icon_item_soil_bag.png",
            "icon_item_zip_pouch.png",
            "icon_item_fertilizer.png",
            "icon_item_kitchen_base.png",
            "icon_item_seed_brisa.png",
            "icon_item_seed_nevoa.png",
            "icon_item_seed_ambar.png",
        };

        static readonly string[] RequiredExternalDioramaFbx =
        {
            "BecoChuvoso_Diorama.fbx",
            "PracaNoturna_Diorama.fbx",
            "Conveniencia24h_Diorama.fbx",
            "LojaMoveis_Diorama.fbx",
            "PontoUnderground_Diorama.fbx",
        };

        // =====================================================================
        // R1: Estante Geral (Overflow, Prioridade de Consumo, Transição In-Place, Save v2/v1)
        // =====================================================================

        [Test]
        public void R1_EstanteGeral_EndToEndOverflow_GeneralDrainsFirst_AndCycleRebalances()
        {
            var storage = new StorageInventoryState(); // 17/20 insumos primários iniciais
            var batches = new List<ProductBatch>();

            // 1) Preenche exatamente os slots dedicados das 3 categorias (20 / 9 / 8)
            int money = 1000;
            Assert.IsTrue(StorageShelfAndInventoryRules.TryBuyPrimaryInputPack(
                storage, PrimaryInputKind.SoilBag, ref money, out string err0, batches), err0);
            Assert.AreEqual(20, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.PrimaryInputs));

            for (int i = 1; i <= StorageShelfAndInventoryRules.BaseIntermediateSlots; i++)
            {
                Assert.IsTrue(StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(storage, batches, new ProductBatch
                {
                    BatchId = i,
                    Stage = BatchStage.RawHarvest,
                    Grade = CraftGrade.B,
                    QualityScore = 70f,
                }));
            }

            for (int i = 101; i <= 100 + StorageShelfAndInventoryRules.BaseReadySlots; i++)
            {
                Assert.IsTrue(StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(storage, batches, new ProductBatch
                {
                    BatchId = i,
                    Stage = BatchStage.Packaged,
                    Grade = CraftGrade.A,
                    QualityScore = 82f,
                }));
            }

            Assert.AreEqual(9, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.IntermediateStock));
            Assert.AreEqual(8, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.ReadyToSell));
            Assert.AreEqual(0, StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.General));

            // Sem Estante Geral, qualquer novo item é recusado
            Assert.IsFalse(StorageShelfAndInventoryRules.HasRoomInCategory(storage, batches, StorageCategory.PrimaryInputs, 1));
            Assert.IsFalse(StorageShelfAndInventoryRules.HasRoomInCategory(storage, batches, StorageCategory.IntermediateStock, 1));
            Assert.IsFalse(StorageShelfAndInventoryRules.HasRoomInCategory(storage, batches, StorageCategory.ReadyToSell, 1));
            Assert.IsFalse(StorageShelfAndInventoryRules.TryBuyPrimaryInputPack(
                storage, PrimaryInputKind.EmptyZipPouch, ref money, out string fullErr, batches));
            Assert.AreEqual("storage.err.full_primary", fullErr);

            // 2) Adiciona Estante Geral (+12 slots compartilhados) e valida transbordo de todas as categorias
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(storage, 901, StorageCategory.General);
            Assert.AreEqual(12, StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.General));

            // +6 saquinhos ziplock transbordam inteiros para a Estante Geral (6/12)
            Assert.IsTrue(StorageShelfAndInventoryRules.TryBuyPrimaryInputPack(
                storage, PrimaryInputKind.EmptyZipPouch, ref money, out string zipErr, batches), zipErr);
            Assert.AreEqual(6, storage.GetGeneralPrimaryCount(PrimaryInputKind.EmptyZipPouch));
            Assert.AreEqual(12, storage.EmptyZipPouches);

            // +2 sementes Âmbar Lo-Fi transbordam para Estante Geral (8/12)
            Assert.IsTrue(StorageShelfAndInventoryRules.TryBuyPrimaryInputPack(
                storage, PrimaryInputKind.SeedAmbarLoFi, ref money, out string seedErr, batches), seedErr);
            Assert.AreEqual(2, storage.GetGeneralPrimaryCount(PrimaryInputKind.SeedAmbarLoFi));

            // +2 pacotes de terra extra via TryAddPrimaryInputWithOverflow (10/12)
            Assert.IsTrue(StorageShelfAndInventoryRules.TryAddPrimaryInputWithOverflow(
                storage, batches, PrimaryInputKind.SoilBag, 2, out int dedAdded, out int genAdded));
            Assert.AreEqual(0, dedAdded);
            Assert.AreEqual(2, genAdded);

            // +1 lote em processo e +1 lote pronto transbordam para Estante Geral (12/12)
            Assert.IsTrue(StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(storage, batches, new ProductBatch
            {
                BatchId = 201,
                Stage = BatchStage.Cured,
                Grade = CraftGrade.A,
                QualityScore = 76f,
            }));
            Assert.IsTrue(StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(storage, batches, new ProductBatch
            {
                BatchId = 202,
                Stage = BatchStage.Packaged,
                Grade = CraftGrade.S,
                QualityScore = 88f,
            }));

            Assert.AreEqual(12, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.General));
            Assert.AreEqual(20, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.PrimaryInputs));
            Assert.AreEqual(9, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.IntermediateStock));
            Assert.AreEqual(8, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.ReadyToSell));

            // 3) Consumo drena a Estante Geral ANTES da estante dedicada (insumos e lotes)
            int initialDedicatedSoil = storage.SoilBags - storage.GetGeneralPrimaryCount(PrimaryInputKind.SoilBag);
            Assert.IsTrue(StorageShelfAndInventoryRules.TryConsumePlantingInputs(storage, CannabisStrainId.AmbarLoFi, out CannabisStrainId planted));
            Assert.AreEqual(CannabisStrainId.AmbarLoFi, planted);
            Assert.AreEqual(1, storage.GetGeneralPrimaryCount(PrimaryInputKind.SoilBag));
            Assert.AreEqual(1, storage.GetGeneralPrimaryCount(PrimaryInputKind.SeedAmbarLoFi));
            Assert.AreEqual(initialDedicatedSoil, storage.SoilBags - storage.GetGeneralPrimaryCount(PrimaryInputKind.SoilBag));

            int initialDedicatedZips = storage.EmptyZipPouches - storage.GetGeneralPrimaryCount(PrimaryInputKind.EmptyZipPouch);
            Assert.IsTrue(StorageShelfAndInventoryRules.TryConsumeEmptyZipPouch(storage));
            Assert.AreEqual(5, storage.GetGeneralPrimaryCount(PrimaryInputKind.EmptyZipPouch));
            Assert.AreEqual(initialDedicatedZips, storage.EmptyZipPouches - storage.GetGeneralPrimaryCount(PrimaryInputKind.EmptyZipPouch));

            // Prioridade de lote: lote #202 (Geral, QualityScore 88) vence lote dedicado com QualityScore 99!
            batches.Add(new ProductBatch
            {
                BatchId = 999,
                Stage = BatchStage.Packaged,
                Grade = CraftGrade.SPlus,
                QualityScore = 99f,
                StoredInGeneralShelf = false,
            });
            int readyPickIdx = StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                batches,
                b => b.Stage == BatchStage.Packaged,
                b => b.QualityScore);
            Assert.GreaterOrEqual(readyPickIdx, 0);
            Assert.AreEqual(202, batches[readyPickIdx].BatchId);
            Assert.IsTrue(batches[readyPickIdx].StoredInGeneralShelf);

            // Operador também prioriza lote na Estante Geral para embalar e curar
            var placed = new List<PlacedFurnitureItem>
            {
                BasementCatalog.GetSpec(BasementItemKind.PackingBench).ToPlacedItem(1, new GridCoord(1, 1)),
                BasementCatalog.GetSpec(BasementItemKind.CuringRack).ToPlacedItem(2, new GridCoord(4, 1)),
            };
            var opBatches = new List<ProductBatch>
            {
                new ProductBatch { BatchId = 10, Stage = BatchStage.Cured, QualityScore = 95f, StoredInGeneralShelf = false },
                new ProductBatch { BatchId = 11, Stage = BatchStage.Cured, QualityScore = 70f, StoredInGeneralShelf = true },
                new ProductBatch { BatchId = 12, Stage = BatchStage.RawHarvest, QualityScore = 90f, StoredInGeneralShelf = false },
                new ProductBatch { BatchId = 13, Stage = BatchStage.RawHarvest, QualityScore = 60f, StoredInGeneralShelf = true },
            };

            OperatorTaskDecision packDecision = BasementSliceRules.DecideNextOperatorTask(placed, Array.Empty<PotStationState>(), opBatches);
            Assert.AreEqual(OperatorTaskKind.PackBatch, packDecision.Kind);
            Assert.AreEqual(11, packDecision.TargetBatchId);

            // Sem lotes curados, operador escolhe RawHarvest da Estante Geral (#13) antes do dedicado (#12)
            opBatches.RemoveRange(0, 2);
            OperatorTaskDecision cureDecision = BasementSliceRules.DecideNextOperatorTask(placed, Array.Empty<PotStationState>(), opBatches);
            Assert.AreEqual(OperatorTaskKind.CureBatch, cureDecision.Kind);
            Assert.AreEqual(13, cureDecision.TargetBatchId);

            // 4) Ciclo de 4 categorias na estante volta para PrimaryInputs e rebalanceia excessos
            Assert.AreEqual(StorageCategory.PrimaryInputs, StorageShelfAndInventoryRules.CycleShelfCategory(storage, 901, batches));
            Assert.AreEqual(0, storage.TotalGeneralPrimaryInputsCount);
        }

        [Test]
        public void R1_EstanteGeral_InPlacePackaging_SucceedsWhenReady8of8AndGeneral12of12AreFull()
        {
            var storage = new StorageInventoryState();
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(storage, 501, StorageCategory.General);
            var batches = new List<ProductBatch>();

            // ReadyToSell 8/8
            for (int i = 1; i <= StorageShelfAndInventoryRules.BaseReadySlots; i++)
            {
                batches.Add(new ProductBatch
                {
                    BatchId = i,
                    Stage = BatchStage.Packaged,
                    Grade = CraftGrade.A,
                    StoredInGeneralShelf = false,
                });
            }

            // General 12/12 (11 pacotes prontos + 1 broto curado #900)
            for (int i = 100; i < 111; i++)
            {
                batches.Add(new ProductBatch
                {
                    BatchId = i,
                    Stage = BatchStage.Packaged,
                    Grade = CraftGrade.A,
                    StoredInGeneralShelf = true,
                });
            }

            var sourceBud = new ProductBatch
            {
                BatchId = 900,
                QualityScore = 84f,
                AllowedCeiling = CraftGrade.A,
                Grade = CraftGrade.A,
                Stage = BatchStage.Cured,
                Strain = CannabisStrainId.NevoaRoxa,
                Kind = ProductKind.FlowerPack,
                StoredInGeneralShelf = true,
            };
            batches.Add(sourceBud);

            Assert.AreEqual(8, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.ReadyToSell));
            Assert.AreEqual(12, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.General));
            Assert.IsFalse(StorageShelfAndInventoryRules.HasRoomInCategory(storage, batches, StorageCategory.ReadyToSell, 1));
            Assert.IsTrue(StorageShelfAndInventoryRules.HasRoomForStageTransition(storage, batches, sourceBud, BatchStage.Packaged));

            ProductBatch packaged = BasementSliceRules.PackageBatch(sourceBud, zipMiniGameAccuracy01: 0.96f);
            Assert.IsTrue(StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(
                storage, batches, ref packaged, replacingBatchId: sourceBud.BatchId));
            Assert.IsTrue(packaged.StoredInGeneralShelf);
            batches[batches.Count - 1] = packaged;

            Assert.AreEqual(8, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.ReadyToSell));
            Assert.AreEqual(12, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.General));
        }

        [Test]
        public void R1_GameSave_V2RoundTrip_And_V1Migration_PreserveGeneralAndOwnedInventory()
        {
            Assert.AreEqual(3, GameSaveRules.CurrentSchemaVersion);

            // Migração v1 -> v3
            var v1 = new GameSaveSnapshot
            {
                SchemaVersion = 1,
                MoneyDollars = 777,
                SoilBags = 6,
                SeedsBrisaVerde = 3,
                Shelves = new List<SavedShelfDto>
                {
                    new SavedShelfDto { InstanceId = 31, Category = 1, CapacityBonusSlots = 12 },
                },
                Batches = new List<SavedBatchDto>
                {
                    // No schema v1/v2 antigo, CraftGrade.A tinha valor inteiro 3 (sem CraftGrade.E=0)
                    new SavedBatchDto { BatchId = 1, Stage = (int)BatchStage.Cured, Grade = 3, AllowedCeiling = 3, QualityScore = 81f },
                },
                OwnedFurniture = new List<SavedOwnedFurnitureDto>
                {
                    new SavedOwnedFurnitureDto { ItemId = "storage_shelf", Count = 2 },
                },
            };

            var worldFromV1 = new BasementWorldState();
            Assert.IsTrue(GameSaveRules.ApplySnapshotToWorld(v1, worldFromV1));
            Assert.AreEqual(777, worldFromV1.MoneyDollars);
            Assert.AreEqual(6, worldFromV1.Storage.SoilBags);
            Assert.AreEqual(0, worldFromV1.Storage.GeneralSoilBags);
            Assert.AreEqual(StorageCategory.IntermediateStock, StorageShelfAndInventoryRules.GetShelfCategory(worldFromV1.Storage, 31));
            Assert.AreEqual(2, worldFromV1.Storage.GetOwnedFurnitureCount(BasementItemKind.StorageShelf));
            Assert.IsFalse(worldFromV1.Batches[0].StoredInGeneralShelf);

            // Round-trip v2 completo com Estante Geral, overflow nos 7 insumos e lotes
            var source = new BasementWorldState
            {
                MoneyDollars = 1520,
                IsBasementExpanded10x8 = true,
            };
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(source.Storage, 88, StorageCategory.General);
            source.Storage.SoilBags = 8;
            source.Storage.GeneralSoilBags = 3;
            source.Storage.SeedsBrisaVerde = 5;
            source.Storage.GeneralSeedsBrisaVerde = 2;
            source.Storage.SeedsNevoaRoxa = 4;
            source.Storage.GeneralSeedsNevoaRoxa = 1;
            source.Storage.SeedsAmbarLoFi = 2;
            source.Storage.GeneralSeedsAmbarLoFi = 2;
            source.Storage.FertilizerPacks = 3;
            source.Storage.GeneralFertilizerPacks = 1;
            source.Storage.KitchenBases = 4;
            source.Storage.GeneralKitchenBases = 2;
            source.Storage.EmptyZipPouches = 9;
            source.Storage.GeneralEmptyZipPouches = 4;
            source.Storage.AddOwnedFurniture(BasementItemKind.Bed, 1);
            source.Batches.Add(new ProductBatch
            {
                BatchId = 505,
                Stage = BatchStage.Packaged,
                Grade = CraftGrade.S,
                Strain = CannabisStrainId.AmbarLoFi,
                Kind = ProductKind.ArtisanBrownie,
                QualityScore = 91f,
                StoredInGeneralShelf = true,
            });

            GameSaveSnapshot v2 = GameSaveRules.CaptureSnapshot(source);
            Assert.AreEqual(3, v2.SchemaVersion);

            var restored = new BasementWorldState();
            Assert.IsTrue(GameSaveRules.ApplySnapshotToWorld(v2, restored));
            Assert.AreEqual(StorageCategory.General, StorageShelfAndInventoryRules.GetShelfCategory(restored.Storage, 88));
            Assert.AreEqual(3, restored.Storage.GeneralSoilBags);
            Assert.AreEqual(2, restored.Storage.GeneralSeedsBrisaVerde);
            Assert.AreEqual(1, restored.Storage.GeneralSeedsNevoaRoxa);
            Assert.AreEqual(2, restored.Storage.GeneralSeedsAmbarLoFi);
            Assert.AreEqual(1, restored.Storage.GeneralFertilizerPacks);
            Assert.AreEqual(2, restored.Storage.GeneralKitchenBases);
            Assert.AreEqual(4, restored.Storage.GeneralEmptyZipPouches);
            Assert.AreEqual(1, restored.Storage.GetOwnedFurnitureCount(BasementItemKind.Bed));
            Assert.AreEqual(1, restored.Batches.Count);
            Assert.IsTrue(restored.Batches[0].StoredInGeneralShelf);
            Assert.AreEqual(ProductKind.ArtisanBrownie, restored.Batches[0].Kind);
        }

        // =====================================================================
        // R2/R4/R5/R6/R7/R8: Source, Icons (42 PNGs), Dioramas (5 FBXs + Avatar), Localization
        // =====================================================================

        [Test]
        public void R2_R6_UiIconRegistry_ExistsAndMapsAllFurnitureCategoriesInputsProductsAndApps()
        {
            string registryPath = ResolveRepoAssetPath(Path.Combine("Scripts", "Runtime", "UI", "UiIconRegistry.cs"));
            Assert.IsTrue(File.Exists(registryPath), $"UiIconRegistry.cs não encontrado em: {registryPath}");

            string code = File.ReadAllText(registryPath);

            // 13 móveis
            string[] furnitureIconIds =
            {
                "icon_pot_clay", "icon_grow_lamp_uv", "icon_curing_rack", "icon_terpene_infuser",
                "icon_packing_bench", "icon_carbon_filter", "icon_lofi_radio", "icon_fridge",
                "icon_bed", "icon_sofa", "icon_tv_stand", "icon_storage_shelf", "icon_edibles_kitchen",
            };
            foreach (string icon in furnitureIconIds)
                Assert.IsTrue(code.Contains($"\"{icon}\""), $"UiIconRegistry deve mapear o móvel '{icon}'.");

            BasementItemKind[] wave4FurnitureKinds =
            {
                BasementItemKind.ClayPot, BasementItemKind.UvGrowLamp, BasementItemKind.CuringRack,
                BasementItemKind.TerpeneInfuser, BasementItemKind.PackingBench, BasementItemKind.CarbonFilter,
                BasementItemKind.LoFiRadio, BasementItemKind.Fridge, BasementItemKind.Bed,
                BasementItemKind.Sofa, BasementItemKind.TvStand, BasementItemKind.StorageShelf,
                BasementItemKind.EdiblesKitchen,
            };
            foreach (BasementItemKind kind in wave4FurnitureKinds)
                Assert.IsTrue(code.Contains($"BasementItemKind.{kind}"), $"UiIconRegistry deve mapear BasementItemKind.{kind}.");

            // 4 categorias de estoque
            string[] categoryIcons = { "icon_cat_inputs", "icon_cat_in_progress", "icon_cat_ready", "icon_cat_general_shelf" };
            foreach (string icon in categoryIcons)
                Assert.IsTrue(code.Contains($"\"{icon}\""), $"UiIconRegistry deve mapear a categoria '{icon}'.");

            foreach (StorageCategory cat in Enum.GetValues(typeof(StorageCategory)))
                Assert.IsTrue(code.Contains($"StorageCategory.{cat}"), $"UiIconRegistry deve mapear StorageCategory.{cat}.");

            // 7 insumos primários da Wave 4
            string[] primaryIcons =
            {
                "icon_item_soil_bag", "icon_item_seed_brisa", "icon_item_seed_nevoa",
                "icon_item_seed_ambar", "icon_item_fertilizer", "icon_item_kitchen_base", "icon_item_zip_pouch",
            };
            foreach (string icon in primaryIcons)
                Assert.IsTrue(code.Contains($"\"{icon}\""), $"UiIconRegistry deve mapear o insumo '{icon}'.");

            PrimaryInputKind[] wave4PrimaryInputs =
            {
                PrimaryInputKind.SoilBag, PrimaryInputKind.SeedBrisaVerde, PrimaryInputKind.SeedNevoaRoxa,
                PrimaryInputKind.SeedAmbarLoFi, PrimaryInputKind.Fertilizer, PrimaryInputKind.KitchenBase,
                PrimaryInputKind.EmptyZipPouch,
            };
            foreach (PrimaryInputKind inputKind in wave4PrimaryInputs)
                Assert.IsTrue(code.Contains($"PrimaryInputKind.{inputKind}"), $"UiIconRegistry deve mapear PrimaryInputKind.{inputKind}.");

            // 4 produtos (3 flores + brownie)
            string[] productIcons =
            {
                "icon_prod_flower_brisa", "icon_prod_flower_nevoa", "icon_prod_flower_ambar", "icon_prod_brownie",
            };
            foreach (string icon in productIcons)
                Assert.IsTrue(code.Contains($"\"{icon}\""), $"UiIconRegistry deve mapear o produto '{icon}'.");

            // 8 apps principais do celular Schedule I
            string[] corePhoneApps =
            {
                "orders", "products", "shops", "underground", "crew", "map", "grimoire", "radio",
            };
            foreach (string app in corePhoneApps)
            {
                Assert.IsTrue(
                    code.Contains($"\"{app}\"") && code.Contains($"\"icon_app_{app}\""),
                    $"UiIconRegistry deve mapear o app '{app}' -> 'icon_app_{app}'.");
            }
        }

        [Test]
        public void R6_All42RequiredPngIcons_ExistWithValidNonEmptyPngHeaders()
        {
            Assert.AreEqual(42, Required42PngIcons.Length, "Lista de contrato deve cobrir exatamente 42 PNGs.");

            string iconsDir = ResolveRepoAssetPath(Path.Combine("Resources", "UI", "Icons"));
            Assert.IsTrue(Directory.Exists(iconsDir), $"Pasta de ícones não encontrada: {iconsDir}");

            foreach (string fileName in Required42PngIcons)
            {
                string fullPath = Path.Combine(iconsDir, fileName);
                Assert.IsTrue(File.Exists(fullPath), $"Ícone PNG obrigatório ausente: {fullPath}");

                byte[] bytes = File.ReadAllBytes(fullPath);
                Assert.Greater(bytes.Length, 128, $"Ícone PNG vazio/corrompido ({bytes.Length} bytes): {fileName}");

                for (int i = 0; i < PngMagicHeader.Length; i++)
                {
                    Assert.AreEqual(
                        PngMagicHeader[i],
                        bytes[i],
                        $"Assinatura PNG inválida no byte {i} de {fileName}.");
                }
            }
        }

        [Test]
        public void R3_R7_All5ExternalDioramasAndAvatarV3Fbx_ExistAndAreNonEmpty()
        {
            string modelsDir = ResolveRepoAssetPath(Path.Combine("Resources", "Art", "Models"));
            Assert.IsTrue(Directory.Exists(modelsDir), $"Pasta de modelos 3D não encontrada: {modelsDir}");

            string avatarPath = Path.Combine(modelsDir, "AvatarAlquimista_LoFi.fbx");
            Assert.IsTrue(File.Exists(avatarPath), $"AvatarAlquimista_LoFi.fbx não encontrado em: {avatarPath}");
            Assert.Greater(new FileInfo(avatarPath).Length, 1024, "AvatarAlquimista_LoFi.fbx está vazio/corrompido.");

            foreach (string dioramaName in RequiredExternalDioramaFbx)
            {
                string fbxPath = Path.Combine(modelsDir, dioramaName);
                Assert.IsTrue(File.Exists(fbxPath), $"Diorama externo FBX ausente: {fbxPath}");
                Assert.Greater(new FileInfo(fbxPath).Length, 1024, $"Diorama externo FBX vazio/corrompido: {dioramaName}");
            }
        }

        [Test]
        public void R2_R4_R5_R8_LocalizationCsv_ContainsAllWave4KeysInAll4Languages()
        {
            string csvPath = ResolveRepoAssetPath(Path.Combine("Resources", "Localization", "strings.csv"));
            Assert.IsTrue(File.Exists(csvPath), $"strings.csv não encontrado em: {csvPath}");

            byte[] rawBytes = File.ReadAllBytes(csvPath);
            bool hasBom = rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF;
            Assert.IsFalse(hasBom, "strings.csv não deve conter BOM UTF-8.");

            string csvText = Encoding.UTF8.GetString(rawBytes);
            LocalizationCsvValidatorRules.ValidationReport report =
                LocalizationCsvValidatorRules.ValidateCsvText(csvText, ExpectedLanguages);
            Assert.IsTrue(report.IsValid, "strings.csv inválido:\n" + string.Join("\n", report.Errors));

            var keysPresent = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in csvText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                int commaIdx = line.IndexOf(',');
                if (commaIdx > 0)
                    keysPresent.Add(line.Substring(0, commaIdx).Trim());
            }

            string[] requiredWave4Keys =
            {
                "storage.cat.general",
                "storage.popover.general_empty",
                "phone.app.orders",
                "phone.app.products",
                "phone.app.shops",
                "phone.app.underground",
                "phone.app.crew",
                "phone.app.map",
                "phone.app.grimoire",
                "phone.app.radio",
                "phone.home.title",
                "phone.back",
                "phone.home_btn",
                "phone.deal.counter_offer",
                "phone.deal.counter_accepted",
                "phone.deal.counter_rejected",
                "phone.deal.decline",
                "phone.orders.go_underground",
                "phone.products.title",
                "phone.shops.title",
                "phone.shops.restock_title",
                "phone.map.title",
                "phone.map.go",
                "nav.hardware_btn",
                "nav.hardware_back_basement",
                "nav.underground_btn",
                "nav.underground_back_basement",
                "shop.hardware.title",
                "shop.hardware.subtitle",
                "shop.hardware.buy_btn",
                "shop.hardware.owned_badge",
                "shop.hardware.expand_btn",
                "shop.bought_to_build",
                "shop.underground.title",
                "shop.underground.subtitle",
                "shop.underground.contact_kael_name",
                "shop.underground.contact_kael_role",
                "shop.underground.contact_kael_pitch",
                "shop.underground.buy_seed_btn",
                "shop.underground.select_strain",
                "shop.underground.active_strain",
                "build.mode.store",
                "build.store.hint",
                "build.stored_toast",
                "build.err.none_in_inventory",
                "build.err.pot_not_empty",
                "build.go_shop_btn",
                "build.owned_count",
            };

            foreach (string key in requiredWave4Keys)
                Assert.IsTrue(keysPresent.Contains(key), $"Chave obrigatória da Wave 4 ausente em strings.csv: {key}");
        }

        [Test]
        public void R2_R5_HudSource_HasZeroLeftAccentStripes_AndNoInlineSeedBuyBypass()
        {
            string hudPath = ResolveRepoAssetPath(Path.Combine("Scripts", "Runtime", "UI", "BasementHudController.cs"));
            Assert.IsTrue(File.Exists(hudPath), $"BasementHudController.cs não encontrado em: {hudPath}");

            string code = File.ReadAllText(hudPath);
            Assert.IsFalse(code.Contains("card.style.borderLeft"), "Proibido usar faixa lateral border-left em cards da HUD.");
            Assert.IsFalse(code.Contains("borderLeftWidth = 3"), "Proibido usar borderLeftWidth = 3 em cards da HUD.");
            Assert.IsTrue(code.Contains("UiIconRegistry"), "BasementHudController deve consumir UiIconRegistry.");
            Assert.IsTrue(code.Contains("UndergroundShopRules.GetActiveContacts()"), "Loja Underground deve exibir apenas contatos ativos via UndergroundShopRules.GetActiveContacts().");

            // Sem bypass inline de compra de semente fora do Ponto Underground (em RebuildStoragePopover / Restock do celular)
            Assert.IsFalse(
                Regex.IsMatch(code, @"TryBuyPrimaryInput\s*\(\s*PrimaryInputKind\.Seed"),
                "HUD/Popover/Restock não podem oferecer bypass direto de compra de sementes fora da Loja Underground.");
        }

        // =====================================================================
        // R3: Câmera Zoom-Out Padrão & Cama Invertida em (0, 5)
        // =====================================================================

        [Test]
        public void R3_R7_CameraBoomScalesSmoothlyAcrossRoomSizes_8x6_10x8_12x10()
        {
            float boom8x6 = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(8, 6);
            float boom10x8 = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(10, 8);
            float boom12x10 = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(12, 10);
            float boom14x12 = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(14, 12);

            Assert.AreEqual(19.05f, boom8x6, 0.25f);
            Assert.AreEqual(23.00f, boom10x8, 0.25f);
            Assert.GreaterOrEqual(boom12x10, 26.0f);
            Assert.Less(boom8x6, boom10x8);
            Assert.Less(boom10x8, boom12x10);
            Assert.Less(boom12x10, boom14x12);
            Assert.LessOrEqual(boom14x12, 34.0f);

            // Escala suave e previsível entre gerações: diferença entre 8x6->10x8 e 10x8->12x10 é proporcional
            float step1 = boom10x8 - boom8x6;
            float step2 = boom12x10 - boom10x8;
            Assert.AreEqual(step1, step2, 0.5f);

            float tighterBoom = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(8, 6, marginFactor: 0.85f);
            float widerBoom = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(8, 6, marginFactor: 1.10f);
            Assert.Less(tighterBoom, boom8x6);
            Assert.Greater(widerBoom, boom8x6);
        }

        [Test]
        public void R3_InvertedBedAt05Rot0_PassesCanPlace_ResolvesBedside14_AndProtectsAccess()
        {
            var door = new GridCoord(3, 0);
            var placed = new List<PlacedFurnitureItem>();

            PlacedFurnitureItem bed = BasementCatalog.GetSpec(BasementItemKind.Bed)
                .ToPlacedItem(instanceId: 50, origin: new GridCoord(0, 5), quarterTurnsClockwise: 0);

            Assert.IsTrue(RoomGridRules.TryResolveInteractionCell(8, 6, in bed, out GridCoord bedsideCell));
            Assert.AreEqual(new GridCoord(1, 4), bedsideCell);
            Assert.IsTrue(RoomGridRules.CanPlaceItem(8, 6, door, in bed, placed, out string reason), reason);
            placed.Add(bed);

            // Bloquear (1, 4) recusa com blocks_station_access
            PlacedFurnitureItem blocker = BasementCatalog.GetSpec(BasementItemKind.ClayPot)
                .ToPlacedItem(instanceId: 51, origin: new GridCoord(1, 4), quarterTurnsClockwise: 0);
            Assert.IsFalse(RoomGridRules.CanPlaceItem(8, 6, door, in blocker, placed, out string blockErr));
            Assert.AreEqual("grid.refusal.blocks_station_access", blockErr);

            // Outras estações (ex.: Vaso na borda norte com frente pra fora) continuam exigindo sua célula frontal única
            PlacedFurnitureItem edgePot = BasementCatalog.GetSpec(BasementItemKind.ClayPot)
                .ToPlacedItem(instanceId: 52, origin: new GridCoord(4, 5), quarterTurnsClockwise: 0);
            Assert.IsFalse(RoomGridRules.TryResolveInteractionCell(8, 6, in edgePot, out _));
            Assert.IsFalse(RoomGridRules.CanPlaceItem(8, 6, door, in edgePot, placed, out string potErr));
            Assert.AreEqual("grid.refusal.front_blocked_wall", potErr);
        }

        // =====================================================================
        // R4/R5: PhoneDealRules & UndergroundShopRules & Build Inventory
        // =====================================================================

        [Test]
        public void R4_PhoneDealRules_SingleAttemptLock_AndDeterministicAcceptReject()
        {
            // Chances canônicas
            var stdOrder = new ClientPhoneOrder { BasePricePerPack = 100, RequiredCount = 2, IsVipSubscription = false };
            Assert.AreEqual(0.85f, PhoneDealRules.ComputeCounterOfferAcceptChance01(stdOrder, priceBoostPct: 10, extraPacks: 0), 1e-4f);
            Assert.AreEqual(0.60f, PhoneDealRules.ComputeCounterOfferAcceptChance01(stdOrder, priceBoostPct: 20, extraPacks: 0), 1e-4f);

            // Pedido nulo ou sem aumento real é recusado sem travar
            Assert.IsFalse(PhoneDealRules.TryEvaluateCounterOffer(stdOrder, 0, 0, ref DummyRng, out _));
            Assert.IsFalse(stdOrder.CounterOfferAttempted);

            // Procura deterministicamente uma semente que aceita (+20%, +1 pack) e outra que recusa
            uint? acceptSeed = null;
            uint? rejectSeed = null;
            for (uint s = 1; s <= 256 && (!acceptSeed.HasValue || !rejectSeed.HasValue); s++)
            {
                uint rng = s;
                var probe = new ClientPhoneOrder { BasePricePerPack = 100, RequiredCount = 2 };
                Assert.IsTrue(PhoneDealRules.TryEvaluateCounterOffer(probe, priceBoostPct: 20, extraPacks: 1, ref rng, out bool ok));
                if (ok && !acceptSeed.HasValue)
                    acceptSeed = s;
                if (!ok && !rejectSeed.HasValue)
                    rejectSeed = s;
            }

            Assert.IsTrue(acceptSeed.HasValue, "Deveria existir semente determinística aceita para +20%/+1.");
            Assert.IsTrue(rejectSeed.HasValue, "Deveria existir semente determinística recusada para +20%/+1.");

            // Caso aceito: atualiza preço/quantidade, grava bônus e trava novas tentativas
            uint rngAccept = acceptSeed.Value;
            var acceptedOrder = new ClientPhoneOrder { BasePricePerPack = 100, RequiredCount = 2 };
            Assert.IsTrue(PhoneDealRules.TryEvaluateCounterOffer(acceptedOrder, 20, 1, ref rngAccept, out bool accepted));
            Assert.IsTrue(accepted);
            Assert.IsTrue(acceptedOrder.CounterOfferAttempted);
            Assert.IsTrue(acceptedOrder.CounterOfferAccepted);
            Assert.AreEqual(20, acceptedOrder.CounterOfferBonusPct);
            Assert.AreEqual(120, acceptedOrder.BasePricePerPack);
            Assert.AreEqual(3, acceptedOrder.RequiredCount);

            // 2ª tentativa no mesmo pedido é bloqueada sem alterar nada
            Assert.IsFalse(PhoneDealRules.TryEvaluateCounterOffer(acceptedOrder, 10, 1, ref rngAccept, out bool secondAccepted));
            Assert.IsFalse(secondAccepted);
            Assert.AreEqual(120, acceptedOrder.BasePricePerPack);
            Assert.AreEqual(3, acceptedOrder.RequiredCount);

            // Caso recusado: mantém valores originais e também trava novas tentativas
            uint rngReject = rejectSeed.Value;
            var rejectedOrder = new ClientPhoneOrder { BasePricePerPack = 100, RequiredCount = 2 };
            Assert.IsTrue(PhoneDealRules.TryEvaluateCounterOffer(rejectedOrder, 20, 1, ref rngReject, out bool rejectedResult));
            Assert.IsFalse(rejectedResult);
            Assert.IsTrue(rejectedOrder.CounterOfferAttempted);
            Assert.IsFalse(rejectedOrder.CounterOfferAccepted);
            Assert.AreEqual(0, rejectedOrder.CounterOfferBonusPct);
            Assert.AreEqual(100, rejectedOrder.BasePricePerPack);
            Assert.AreEqual(2, rejectedOrder.RequiredCount);
            Assert.IsFalse(PhoneDealRules.TryEvaluateCounterOffer(rejectedOrder, 10, 0, ref rngReject, out _));
        }

        static uint DummyRng = 42u;

        [Test]
        public void R5_UndergroundShopRules_OnlyKaelSeedsActive_WithInactiveFutureContacts_AndBuildInventoryFlow()
        {
            IReadOnlyList<UndergroundContactSpec> active = UndergroundShopRules.GetActiveContacts();
            Assert.AreEqual(1, active.Count);
            Assert.AreEqual(UndergroundShopRules.KaelContactId, active[0].ContactId);
            Assert.IsTrue(active[0].IsActiveInCurrentRelease);
            CollectionAssert.AreEquivalent(
                new[]
                {
                    PrimaryInputKind.SeedBrisaVerde,
                    PrimaryInputKind.SeedNevoaRoxa,
                    PrimaryInputKind.SeedAmbarLoFi,
                },
                active[0].OfferedInputs);

            // Contatos futuros estruturados permanecem inativos nesta entrega
            int inactiveCount = 0;
            foreach (UndergroundContactSpec spec in UndergroundShopRules.AllContacts)
            {
                if (!spec.IsActiveInCurrentRelease)
                    inactiveCount++;
            }
            Assert.GreaterOrEqual(inactiveCount, 2);

            // Fluxo estilo The Sims: comprar móvel para inventário de construção -> consumir ao posicionar
            var storage = new StorageInventoryState();
            int money = 500;
            int shelfCost = BasementCatalog.GetSpec(BasementItemKind.StorageShelf).CostDollars;

            Assert.IsFalse(StorageShelfAndInventoryRules.TryConsumeOwnedFurnitureForBuild(
                storage, BasementItemKind.StorageShelf, out string emptyBuildErr));
            Assert.AreEqual("build.err.none_in_inventory", emptyBuildErr);

            Assert.IsFalse(StorageShelfAndInventoryRules.TryBuyFurnitureToInventory(
                storage, BasementItemKind.EdiblesKitchen, isBasementExpanded10x8: false, ref money, out string lockedErr));
            Assert.AreEqual("expansion.locked_hint", lockedErr);

            Assert.IsTrue(StorageShelfAndInventoryRules.TryBuyFurnitureToInventory(
                storage, BasementItemKind.StorageShelf, isBasementExpanded10x8: false, ref money, out string buyErr), buyErr);
            Assert.AreEqual(500 - shelfCost, money);
            Assert.AreEqual(1, storage.GetOwnedFurnitureCount(BasementItemKind.StorageShelf));

            Assert.IsTrue(StorageShelfAndInventoryRules.TryConsumeOwnedFurnitureForBuild(
                storage, BasementItemKind.StorageShelf, out string consumeErr), consumeErr);
            Assert.AreEqual(0, storage.GetOwnedFurnitureCount(BasementItemKind.StorageShelf));
        }

        [Test]
        public void R1_EdiblesKitchen_WithGeneralKitchenBase_HasRoomWhenReady8of8AndGeneral12of12()
        {
            var storage = new StorageInventoryState
            {
                KitchenBases = 2,
                GeneralKitchenBases = 1,
            };
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(storage, 801, StorageCategory.General);
            var batches = new List<ProductBatch>();

            // ReadyToSell dedicado cheio (8/8)
            for (int i = 1; i <= StorageShelfAndInventoryRules.BaseReadySlots; i++)
            {
                batches.Add(new ProductBatch
                {
                    BatchId = i,
                    Stage = BatchStage.Packaged,
                    Grade = CraftGrade.A,
                    StoredInGeneralShelf = false,
                });
            }

            // Estante Geral cheia (12/12): 1 GeneralKitchenBase + 11 pacotes prontos em Geral
            for (int i = 100; i < 111; i++)
            {
                batches.Add(new ProductBatch
                {
                    BatchId = i,
                    Stage = BatchStage.Packaged,
                    Grade = CraftGrade.A,
                    StoredInGeneralShelf = true,
                });
            }

            // 2 brotos dedicados (fora da Estante Geral)
            var budA = new ProductBatch
            {
                BatchId = 201,
                Stage = BatchStage.Cured,
                Grade = CraftGrade.A,
                StoredInGeneralShelf = false,
            };
            var budB = new ProductBatch
            {
                BatchId = 202,
                Stage = BatchStage.Cured,
                Grade = CraftGrade.A,
                StoredInGeneralShelf = false,
            };
            batches.Add(budA);
            batches.Add(budB);

            Assert.AreEqual(8, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.ReadyToSell));
            Assert.AreEqual(12, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.General));

            // Consumir GeneralKitchenBases >= 1 libera 1 slot na Estante Geral para o brownie!
            Assert.IsTrue(StorageShelfAndInventoryRules.HasRoomForEdiblesCraft(storage, batches, in budA, in budB));

            // Sem GeneralKitchenBases (trocando a vaga da Geral para outro pacote) e ambos brotos dedicados -> sem vaga para brownie
            storage.GeneralKitchenBases = 0;
            batches.Add(new ProductBatch
            {
                BatchId = 111,
                Stage = BatchStage.Packaged,
                Grade = CraftGrade.A,
                StoredInGeneralShelf = true,
            });
            Assert.AreEqual(12, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.General));
            Assert.IsFalse(StorageShelfAndInventoryRules.HasRoomForEdiblesCraft(storage, batches, in budA, in budB));

            // Se pelo menos 1 dos brotos estiver na Estante Geral, removê-lo libera 1 vaga na Geral mesmo sem GeneralKitchenBases
            var generalBud = new ProductBatch
            {
                BatchId = 203,
                Stage = BatchStage.Cured,
                Grade = CraftGrade.A,
                StoredInGeneralShelf = true,
            };
            batches[batches.Count - 1] = generalBud;
            Assert.AreEqual(12, StorageShelfAndInventoryRules.GetCategoryUsedCount(storage, batches, StorageCategory.General));
            Assert.IsTrue(StorageShelfAndInventoryRules.HasRoomForEdiblesCraft(storage, batches, in budA, in generalBud));
        }

        [Test]
        public void R1_BasementRoomController_RebuildSceneFromWorldState_RestoresNextBatchId()
        {
            string roomControllerPath = ResolveRepoAssetPath(Path.Combine("Scripts", "Runtime", "Room", "BasementRoomController.cs"));
            Assert.IsTrue(File.Exists(roomControllerPath), $"BasementRoomController.cs não encontrado em: {roomControllerPath}");

            string code = File.ReadAllText(roomControllerPath);

            // 1) RebuildSceneFromWorldState deve restaurar _nextBatchId a partir de _world.Batches
            int rebuildIdx = code.IndexOf("void RebuildSceneFromWorldState()", StringComparison.Ordinal);
            Assert.GreaterOrEqual(rebuildIdx, 0, "Método RebuildSceneFromWorldState() não encontrado.");
            int nextMethodIdx = code.IndexOf("void BuildRoomDioramaGeometry()", rebuildIdx, StringComparison.Ordinal);
            Assert.Greater(nextMethodIdx, rebuildIdx);
            string rebuildBody = code.Substring(rebuildIdx, nextMethodIdx - rebuildIdx);

            Assert.IsTrue(
                rebuildBody.Contains("_world.Batches") && rebuildBody.Contains("_nextBatchId"),
                "RebuildSceneFromWorldState() deve restaurar _nextBatchId a partir do maior BatchId em _world.Batches para evitar colisões após Load!");

            // 2) EdiblesKitchen deve validar HasRoomForEdiblesCraft, exigir idxB >= 0 sem duplicar budA e checar retorno de AssignBatchSlotWithOverflow
            int ediblesIdx = code.IndexOf("case BasementItemKind.EdiblesKitchen:", StringComparison.Ordinal);
            Assert.GreaterOrEqual(ediblesIdx, 0, "Case EdiblesKitchen não encontrado.");
            int potCaseIdx = code.IndexOf("case BasementItemKind.ClayPot:", ediblesIdx, StringComparison.Ordinal);
            Assert.Greater(potCaseIdx, ediblesIdx);
            string ediblesBody = code.Substring(ediblesIdx, potCaseIdx - ediblesIdx);

            Assert.IsTrue(
                ediblesBody.Contains("HasRoomForEdiblesCraft"),
                "EdiblesKitchen deve verificar StorageShelfAndInventoryRules.HasRoomForEdiblesCraft.");
            Assert.IsFalse(
                ediblesBody.Contains("idxB >= 0 ? _world.Batches[idxB] : budA"),
                "EdiblesKitchen não pode duplicar budA quando idxB < 0!");
            Assert.IsTrue(
                Regex.IsMatch(ediblesBody, @"(if\s*\(\s*!|bool\s+\w+\s*=\s*)(StorageShelfAndInventoryRules\.)?AssignBatchSlotWithOverflow"),
                "EdiblesKitchen deve verificar o retorno booleano de AssignBatchSlotWithOverflow.");
        }

        static string ResolveRepoAssetPath(string relativeFromAssetsGame, [CallerFilePath] string callerFile = "")
        {
            if (!string.IsNullOrEmpty(callerFile))
            {
                DirectoryInfo dir = Directory.GetParent(callerFile);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "_Game", relativeFromAssetsGame);
                    if (File.Exists(candidate) || Directory.Exists(candidate))
                        return candidate;
                    dir = dir.Parent;
                }
            }

            return Path.GetFullPath(Path.Combine("Assets", "_Game", relativeFromAssetsGame));
        }
    }
}
