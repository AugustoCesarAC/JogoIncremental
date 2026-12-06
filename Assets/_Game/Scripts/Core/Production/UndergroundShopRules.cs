using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public sealed class UndergroundContactSpec
    {
        public readonly string ContactId;
        public readonly string NameKey;
        public readonly string RoleKey;
        public readonly string PitchKey;
        public readonly bool IsActiveInCurrentRelease;
        public readonly PrimaryInputKind[] OfferedInputs;

        public UndergroundContactSpec(
            string contactId,
            string nameKey,
            string roleKey,
            string pitchKey,
            bool isActiveInCurrentRelease,
            PrimaryInputKind[] offeredInputs)
        {
            ContactId = contactId ?? string.Empty;
            NameKey = nameKey ?? string.Empty;
            RoleKey = roleKey ?? string.Empty;
            PitchKey = pitchKey ?? string.Empty;
            IsActiveInCurrentRelease = isActiveInCurrentRelease;
            OfferedInputs = offeredInputs ?? Array.Empty<PrimaryInputKind>();
        }
    }

    /// <summary>
    /// Catálogo puro (zero UnityEngine) dos contatos da Loja Underground.
    /// Nesta entrega apenas Kael (sementes e cepas) está ativo; outros contatos permanecem estruturados para expansões futuras.
    /// </summary>
    public static class UndergroundShopRules
    {
        public const string KaelContactId = "kael_seeds";
        public const string MiraContactId = "mira_extracts";
        public const string CorvoContactId = "corvo_blackmarket";

        private static readonly UndergroundContactSpec[] Contacts =
        {
            new UndergroundContactSpec(
                KaelContactId,
                nameKey: "shop.underground.contact_kael_name",
                roleKey: "shop.underground.contact_kael_role",
                pitchKey: "shop.underground.contact_kael_pitch",
                isActiveInCurrentRelease: true,
                offeredInputs: new[]
                {
                    PrimaryInputKind.SeedBrisaVerde,
                    PrimaryInputKind.SeedNevoaRoxa,
                    PrimaryInputKind.SeedAmbarLoFi,
                }),
            new UndergroundContactSpec(
                MiraContactId,
                nameKey: "shop.underground.contact_mira_name",
                roleKey: "shop.underground.contact_mira_role",
                pitchKey: "shop.underground.contact_mira_pitch",
                isActiveInCurrentRelease: false,
                offeredInputs: Array.Empty<PrimaryInputKind>()),
            new UndergroundContactSpec(
                CorvoContactId,
                nameKey: "shop.underground.contact_corvo_name",
                roleKey: "shop.underground.contact_corvo_role",
                pitchKey: "shop.underground.contact_corvo_pitch",
                isActiveInCurrentRelease: false,
                offeredInputs: Array.Empty<PrimaryInputKind>()),
        };

        public static IReadOnlyList<UndergroundContactSpec> AllContacts => Contacts;

        public static IReadOnlyList<UndergroundContactSpec> GetActiveContacts()
        {
            var active = new List<UndergroundContactSpec>(Contacts.Length);
            for (int i = 0; i < Contacts.Length; i++)
            {
                if (Contacts[i].IsActiveInCurrentRelease)
                    active.Add(Contacts[i]);
            }
            return active;
        }

        public static bool TryGetContact(string contactId, out UndergroundContactSpec spec)
        {
            if (!string.IsNullOrEmpty(contactId))
            {
                for (int i = 0; i < Contacts.Length; i++)
                {
                    if (string.Equals(Contacts[i].ContactId, contactId, StringComparison.Ordinal))
                    {
                        spec = Contacts[i];
                        return true;
                    }
                }
            }

            spec = null;
            return false;
        }
    }
}
