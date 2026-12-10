using System;
using System.Collections;
using System.Reflection;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Reads Coop's player-to-player conversation state on this client (read only, by reflection: no compile-time
    /// dependency on Coop and nothing of Coop's copied). Coop shows its options under the dialogue token
    /// <see cref="InitialToken"/> while <c>PlayerPartyInteractionDialogState.Phase</c> is InitialOptions, which only the
    /// player who started the conversation sees.
    /// </summary>
    internal static class CoopDialogState
    {
        internal const string InitialToken = "coop_player_party_interaction_initial";
        private const string StateTypeName = "GameInterface.Services.MapEvents.PlayerPartyInteractions.PlayerPartyInteractionDialogState";
        private const string InitialLineId = "coop_player_party_interaction_initial_line";
        private const string InitialOptionsPhase = "InitialOptions";

        private static bool _searched;
        private static PropertyInfo _hasActiveState;
        private static PropertyInfo _phase;
        private static PropertyInfo _isHostile;
        private static bool _tokenChecked;
        private static bool _tokenFound;

        /// <summary>Coop's dialogue state type was found.</summary>
        internal static bool Found
        {
            get
            {
                Resolve();
                return _hasActiveState != null && _phase != null;
            }
        }

        /// <summary>A Coop player conversation is open on this machine (or being set up).</summary>
        internal static bool HasActiveState => ReadBool(_hasActiveState);

        /// <summary>Coop shows its first options (we started the conversation) and the meeting is not hostile.</summary>
        internal static bool ShowsInitialOptions
        {
            get
            {
                if (!Found || !ReadBool(_hasActiveState)) return false;
                try
                {
                    var phase = _phase.GetValue(null);
                    return phase != null && phase.ToString() == InitialOptionsPhase && !ReadBool(_isHostile);
                }
                catch (Exception ex)
                {
                    Log.Error(CoopMarchFeature.FeatureId, ex, "reading Coop's dialogue phase");
                    return false;
                }
            }
        }

        /// <summary>
        /// Once per campaign: Coop's dialogue state and its first-options line exist. If not, the march lines never show
        /// and the log says so once.
        /// </summary>
        internal static bool CheckTokensOnce()
        {
            if (_tokenChecked) return _tokenFound;
            _tokenChecked = true;
            if (!Found)
            {
                Log.Warn("[" + CoopMarchFeature.FeatureId + "] Coop's player conversation state (" + StateTypeName +
                         ") was not found: the \"march together\" line is not offered.");
                return _tokenFound = false;
            }

            var lines = HasSentence(InitialLineId);
            if (lines == false)
            {
                Log.Warn("[" + CoopMarchFeature.FeatureId + "] Coop's dialogue token \"" + InitialToken +
                         "\" has no lines in this game: the \"march together\" line is not offered.");
                return _tokenFound = false;
            }

            if (lines == null)
                Log.Info("[" + CoopMarchFeature.FeatureId + "] could not list the game's dialogue lines; the march line relies on Coop's token \"" + InitialToken + "\".");
            return _tokenFound = true;
        }

        internal static void Reset()
        {
            _tokenChecked = false;
            _tokenFound = false;
        }

        /// <summary>True/false when the game's dialogue lines could be listed; null when they could not.</summary>
        private static bool? HasSentence(string id)
        {
            try
            {
                var manager = Campaign.Current?.ConversationManager;
                var field = manager?.GetType().GetField("_sentences", BindingFlags.Instance | BindingFlags.NonPublic);
                if (!(field?.GetValue(manager) is IEnumerable sentences)) return null;
                foreach (var sentence in sentences)
                {
                    if (sentence is TaleWorlds.CampaignSystem.Conversation.ConversationSentence s && s.Id == id) return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                Log.Error(CoopMarchFeature.FeatureId, ex, "listing dialogue lines");
                return null;
            }
        }

        private static bool ReadBool(PropertyInfo property)
        {
            if (property == null) return false;
            try
            {
                return property.GetValue(null) is bool value && value;
            }
            catch (Exception ex)
            {
                Log.Error(CoopMarchFeature.FeatureId, ex, "reading Coop's dialogue state");
                return false;
            }
        }

        private static void Resolve()
        {
            if (_searched) return;
            _searched = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type type;
                    try
                    {
                        type = asm.GetType(StateTypeName, false);
                    }
                    catch
                    {
                        continue;
                    }

                    if (type == null) continue;
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                    var hasActive = type.GetProperty("HasActiveState", flags);
                    var phase = type.GetProperty("Phase", flags);
                    if (hasActive?.PropertyType != typeof(bool) || phase == null || !phase.PropertyType.IsEnum) continue;
                    _hasActiveState = hasActive;
                    _phase = phase;
                    var hostile = type.GetProperty("IsHostile", flags);
                    _isHostile = hostile?.PropertyType == typeof(bool) ? hostile : null;
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Error(CoopMarchFeature.FeatureId, ex, "finding Coop's dialogue state");
            }
        }
    }
}
