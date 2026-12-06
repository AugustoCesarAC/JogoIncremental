using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace JogoIncremental
{
    /// <summary>
    /// Registro central em cache de ícones PNG 256×256 carregados de <c>Resources/UI/Icons/</c>.
    /// Degrada graciosamente para <c>null</c> quando o recurso não existe ou em testes headless.
    /// </summary>
    public static class UiIconRegistry
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
        }

        public static Texture2D GetIcon(string iconName)
        {
            if (string.IsNullOrWhiteSpace(iconName))
                return null;

            if (Cache.TryGetValue(iconName, out Texture2D cached))
                return cached;

            Texture2D tex = Resources.Load<Texture2D>("UI/Icons/" + iconName);
            Cache[iconName] = tex;
            return tex;
        }

        public static Image CreateIconImage(string iconName, float sizePx, float marginRightPx = 0f)
        {
            return CreateIconImage(GetIcon(iconName), sizePx, marginRightPx);
        }

        public static Image CreateIconImage(Texture2D texture, float sizePx, float marginRightPx = 0f)
        {
            var img = new Image
            {
                image = texture,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore,
            };
            img.style.width = sizePx;
            img.style.height = sizePx;
            img.style.flexShrink = 0f;
            if (marginRightPx > 0f)
                img.style.marginRight = marginRightPx;
            if (texture == null)
                img.style.backgroundColor = new Color(0.24f, 0.27f, 0.34f, 0.55f);
            return img;
        }

        public static Texture2D GetFurnitureIcon(BasementItemKind kind)
        {
            string iconName = kind switch
            {
                BasementItemKind.ClayPot => "icon_pot_clay",
                BasementItemKind.UvGrowLamp => "icon_grow_lamp_uv",
                BasementItemKind.CuringRack => "icon_curing_rack",
                BasementItemKind.TerpeneInfuser => "icon_terpene_infuser",
                BasementItemKind.PackingBench => "icon_packing_bench",
                BasementItemKind.CarbonFilter => "icon_carbon_filter",
                BasementItemKind.LoFiRadio => "icon_lofi_radio",
                BasementItemKind.Fridge => "icon_fridge",
                BasementItemKind.Bed => "icon_bed",
                BasementItemKind.Sofa => "icon_sofa",
                BasementItemKind.TvStand => "icon_tv_stand",
                BasementItemKind.StorageShelf => "icon_storage_shelf",
                BasementItemKind.EdiblesKitchen => "icon_edibles_kitchen",
                BasementItemKind.ConveyorStraight => "icon_conveyor_straight",
                BasementItemKind.ConveyorCorner => "icon_conveyor_corner",
                BasementItemKind.HopperPuller => "icon_hopper_puller",
                BasementItemKind.CopperDripper => "icon_copper_dripper",
                BasementItemKind.BasicFan => "icon_basic_fan",
                BasementItemKind.IndustrialExhaust => "icon_industrial_exhaust",
                BasementItemKind.BreakerBox => "icon_breaker_box",
                _ => "icon_pot_clay",
            };
            return GetIcon(iconName);
        }

        public static Texture2D GetStorageCategoryIcon(StorageCategory category)
        {
            string iconName = category switch
            {
                StorageCategory.PrimaryInputs => "icon_cat_inputs",
                StorageCategory.IntermediateStock => "icon_cat_in_progress",
                StorageCategory.ReadyToSell => "icon_cat_ready",
                StorageCategory.General => "icon_cat_general_shelf",
                _ => "icon_cat_inputs",
            };
            return GetIcon(iconName);
        }

        public static Texture2D GetPrimaryInputIcon(PrimaryInputKind kind)
        {
            string iconName = kind switch
            {
                PrimaryInputKind.SoilBag => "icon_item_soil_bag",
                PrimaryInputKind.SeedBrisaVerde => "icon_item_seed_brisa",
                PrimaryInputKind.SeedNevoaRoxa => "icon_item_seed_nevoa",
                PrimaryInputKind.SeedAmbarLoFi => "icon_item_seed_ambar",
                PrimaryInputKind.Fertilizer => "icon_item_fertilizer",
                PrimaryInputKind.KitchenBase => "icon_item_kitchen_base",
                PrimaryInputKind.EmptyZipPouch => "icon_item_zip_pouch",
                PrimaryInputKind.OrganicSoilBag => "icon_item_soil_bag",
                PrimaryInputKind.CharcoalRefill => "icon_carbon_filter",
                PrimaryInputKind.IncensePack => "icon_item_fertilizer",
                _ => "icon_item_soil_bag",
            };
            return GetIcon(iconName);
        }

        public static Texture2D GetCollectibleIcon(CollectibleId id)
        {
            string iconName = id switch
            {
                CollectibleId.VinylGolden => "icon_col_vinyl",
                CollectibleId.VintageLantern => "icon_col_lantern",
                CollectibleId.MasterKey => "icon_col_masterkey",
                CollectibleId.CopperSpatula => "icon_col_spatula",
                CollectibleId.GeneticVial => "icon_col_vial",
                CollectibleId.NeighborhoodLegendPlaque => "icon_col_legend_plaque",
                _ => "icon_col_vinyl",
            };
            return GetIcon(iconName);
        }

        public static Texture2D GetProductIcon(ProductKind kind, CannabisStrainId strain)
        {
            if (kind == ProductKind.ArtisanBrownie)
                return GetIcon("icon_prod_brownie") ?? GetIcon("icon_product_brownie");

            string iconName = strain switch
            {
                CannabisStrainId.NevoaRoxa => "icon_prod_flower_nevoa",
                CannabisStrainId.AmbarLoFi => "icon_prod_flower_ambar",
                _ => "icon_prod_flower_brisa",
            };
            return GetIcon(iconName);
        }

        public static Texture2D GetPhoneAppIcon(string appKey)
        {
            if (string.IsNullOrWhiteSpace(appKey))
                return null;

            string iconName = appKey.Trim().ToLowerInvariant() switch
            {
                "orders" => "icon_app_orders",
                "products" => "icon_app_products",
                "shops" => "icon_app_shops",
                "underground" => "icon_app_underground",
                "crew" => "icon_app_crew",
                "map" => "icon_app_map",
                "grimoire" => "icon_app_grimoire",
                "radio" => "icon_app_radio",
                "chat" => "icon_app_chat",
                "reputation" => "icon_app_reputation",
                "catalog" => "icon_app_catalog",
                "mail" => "icon_app_mail",
                _ => "icon_app_" + appKey.Trim().ToLowerInvariant(),
            };
            return GetIcon(iconName);
        }
    }
}
