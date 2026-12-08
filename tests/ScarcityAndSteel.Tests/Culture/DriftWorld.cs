using System.Collections.Generic;
using ScarcityAndSteel.Core.Culture;

namespace ScarcityAndSteel.Tests.Culture
{
    /// <summary>A small hand-made map for drift tests.</summary>
    internal sealed class DriftWorld
    {
        private readonly List<MixtureSite> _sites = new List<MixtureSite>();
        private readonly Dictionary<string, string> _cultures = new Dictionary<string, string>();

        public Dictionary<string, SiteInputs> Inputs { get; } = new Dictionary<string, SiteInputs>();
        public DriftParameters P { get; } = new DriftParameters();
        public MixtureState State { get; } = new MixtureState();
        public MixtureMap Map { get; private set; }

        public DriftWorld Add(string id, SettlementKind kind, double x, double y, string culture, string realm = null,
            string bound = null, string governor = null)
        {
            _sites.Add(new MixtureSite(id, kind, x, y, bound));
            _cultures[id] = culture;
            Inputs[id] = new SiteInputs(realm, governor);
            return this;
        }

        public DriftWorld Build(int initialTenureDays = 840, bool reverseOrder = false)
        {
            var sites = new List<MixtureSite>(_sites);
            if (reverseOrder) sites.Reverse();
            Map = new MixtureMap(sites, P.Radius);
            CultureDrift.EnsureEntries(Map, State, _cultures, Inputs, initialTenureDays);
            return this;
        }

        public void SetRealm(string id, string realm)
        {
            var old = Inputs[id];
            Inputs[id] = new SiteInputs(realm, old.GovernorCulture);
        }

        public void SetGovernor(string id, string governor)
        {
            var old = Inputs[id];
            Inputs[id] = new SiteInputs(old.RealmCulture, governor);
        }

        public void SetMixture(string id, params (string culture, int parts)[] parts)
        {
            var entry = State.Find(id);
            entry.Parts.Clear();
            foreach (var p in parts) entry.Parts[p.culture] = p.parts;
        }

        public void Step(int days = 1)
        {
            for (var d = 0; d < days; d++)
            {
                CultureDrift.Step(Map, State, Inputs, P);
                State.LastStepDay++;
            }
        }

        public MixtureEntry Entry(string id) => State.Find(id);

        public double Share(string id, string culture) => State.Find(id).Share(culture);
    }
}
