using System;
using XRL;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    internal sealed class NpcRescueUniqueStateSnapshot
    {
        private readonly XRLGame _game;
        private readonly GameUnique _exactUnique;
        private readonly bool _hasUniquePart;
        private readonly string _stateKey;
        private readonly string _deathStateKey;
        private readonly bool _stateExisted;
        private readonly string _stateValue;
        private readonly bool _deathStateExisted;
        private readonly bool _deathStateValue;
        private readonly bool _triggeredCaptured;
        private readonly bool _triggeredValue;

        private NpcRescueUniqueStateSnapshot()
        {
        }

        private NpcRescueUniqueStateSnapshot(
            XRLGame game,
            GameUnique exactUnique,
            bool hasUniquePart,
            string stateKey,
            string deathStateKey,
            bool stateExisted,
            string stateValue,
            bool deathStateExisted,
            bool deathStateValue,
            bool triggeredCaptured,
            bool triggeredValue)
        {
            _game = game;
            _exactUnique = exactUnique;
            _hasUniquePart = hasUniquePart;
            _stateKey = stateKey;
            _deathStateKey = deathStateKey;
            _stateExisted = stateExisted;
            _stateValue = stateValue;
            _deathStateExisted = deathStateExisted;
            _deathStateValue = deathStateValue;
            _triggeredCaptured = triggeredCaptured;
            _triggeredValue = triggeredValue;
        }

        public bool HasUniquePart => _hasUniquePart;

        public static bool TryForExactObject(
            GameObject obj,
            out NpcRescueUniqueStateSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            if (obj == null)
            {
                error = "The NPC object is unavailable.";
                return false;
            }

            GameUnique unique = obj.GetPart<GameUnique>();
            if (unique == null)
            {
                snapshot = new NpcRescueUniqueStateSnapshot();
                return true;
            }

            bool triggered;
            if (!NpcRescueRuntime.TryGetGameUniqueTriggered(unique, out triggered))
            {
                error = "The current game build does not expose the GameUnique trigger state safely.";
                return false;
            }

            if (!TryCapture(
                unique,
                true,
                unique.State,
                unique.DeathState,
                triggered,
                out snapshot,
                out error))
            {
                return false;
            }

            string id = NpcRescueRuntime.ObjectId(obj);
            if (string.IsNullOrEmpty(id))
            {
                error = "The exact NPC has no stable object ID.";
                snapshot = null;
                return false;
            }

            if (snapshot._stateExisted
                && !string.IsNullOrEmpty(snapshot._stateValue)
                && !NpcRescueRuntime.HasDelimitedToken(snapshot._stateValue, id))
            {
                error = "GameUnique conflict: state '" + snapshot._stateKey
                    + "' currently points to '" + snapshot._stateValue
                    + "', not this NPC (" + id + ").";
                snapshot = null;
                return false;
            }
            return true;
        }

        public static bool TryForBlueprintCreation(
            GameObjectBlueprint blueprint,
            string requestedSourceId,
            out NpcRescueUniqueStateSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            if (blueprint == null)
            {
                error = "The source blueprint is unavailable.";
                return false;
            }

            GamePartBlueprint part = blueprint.GetPart("GameUnique");
            if (part == null)
            {
                snapshot = new NpcRescueUniqueStateSnapshot();
                return true;
            }

            string stateKey = part.GetParameterString("State", null);
            string deathStateKey = part.GetParameterString("DeathState", null);
            if (!TryCapture(
                null,
                true,
                stateKey,
                deathStateKey,
                false,
                out snapshot,
                out error))
            {
                return false;
            }

            if (!snapshot._stateExisted || string.IsNullOrEmpty(snapshot._stateValue))
            {
                return true;
            }

            if (!NpcRescueRuntime.HasDelimitedToken(snapshot._stateValue, "Dead"))
            {
                error = "GameUnique conflict: state '" + stateKey + "' is '"
                    + snapshot._stateValue
                    + "' and is not marked Dead. The original may still exist in an unloaded zone.";
                snapshot = null;
                return false;
            }

            if (!string.IsNullOrEmpty(requestedSourceId)
                && !NpcRescueRuntime.HasDelimitedToken(snapshot._stateValue, requestedSourceId))
            {
                error = "GameUnique conflict: the corpse SourceID is " + requestedSourceId
                    + ", but state '" + stateKey + "' is '" + snapshot._stateValue + "'.";
                snapshot = null;
                return false;
            }
            return true;
        }

        public void NeutralizeForCreation()
        {
            if (!_hasUniquePart || _game == null)
            {
                return;
            }
            if (!string.IsNullOrEmpty(_stateKey))
            {
                _game.RemoveStringGameState(_stateKey);
            }
            if (!string.IsNullOrEmpty(_deathStateKey))
            {
                _game.RemoveBooleanGameState(_deathStateKey);
            }
        }

        public bool TryApplyAlive(GameObject obj, out string error)
        {
            error = null;
            if (!_hasUniquePart)
            {
                return true;
            }

            GameUnique unique = obj?.GetPart<GameUnique>();
            if (unique == null)
            {
                error = "The created/restored object no longer has its expected GameUnique part.";
                return false;
            }
            if (!string.Equals(unique.State ?? string.Empty, _stateKey ?? string.Empty, StringComparison.Ordinal)
                || !string.Equals(unique.DeathState ?? string.Empty, _deathStateKey ?? string.Empty, StringComparison.Ordinal))
            {
                error = "The created/restored GameUnique keys do not match the validated blueprint state.";
                return false;
            }

            string id = NpcRescueRuntime.ObjectId(obj);
            if (string.IsNullOrEmpty(id))
            {
                error = "The created/restored object has no stable ID.";
                return false;
            }
            if (_game == null
                && (!string.IsNullOrEmpty(_stateKey) || !string.IsNullOrEmpty(_deathStateKey)))
            {
                error = "The active game state is unavailable.";
                return false;
            }

            if (!string.IsNullOrEmpty(_stateKey))
            {
                _game.SetStringGameState(_stateKey, id);
            }
            if (!string.IsNullOrEmpty(_deathStateKey))
            {
                _game.RemoveBooleanGameState(_deathStateKey);
            }
            if (!NpcRescueRuntime.TrySetGameUniqueTriggered(unique, false))
            {
                error = "The GameUnique trigger state could not be reset.";
                return false;
            }
            return true;
        }

        public void Rollback()
        {
            if (!_hasUniquePart)
            {
                return;
            }

            if (_game != null)
            {
                if (!string.IsNullOrEmpty(_stateKey))
                {
                    if (_stateExisted)
                    {
                        _game.SetStringGameState(_stateKey, _stateValue);
                    }
                    else
                    {
                        _game.RemoveStringGameState(_stateKey);
                    }
                }

                if (!string.IsNullOrEmpty(_deathStateKey))
                {
                    if (_deathStateExisted)
                    {
                        _game.SetBooleanGameState(_deathStateKey, _deathStateValue);
                    }
                    else
                    {
                        _game.RemoveBooleanGameState(_deathStateKey);
                    }
                }
            }

            if (_exactUnique != null && _triggeredCaptured)
            {
                NpcRescueRuntime.TrySetGameUniqueTriggered(_exactUnique, _triggeredValue);
            }
        }

        private static bool TryCapture(
            GameUnique exactUnique,
            bool hasUniquePart,
            string stateKey,
            string deathStateKey,
            bool exactTriggered,
            out NpcRescueUniqueStateSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            try
            {
                XRLGame game = The.Game;
                if (game == null
                    && (!string.IsNullOrEmpty(stateKey) || !string.IsNullOrEmpty(deathStateKey)))
                {
                    error = "The active game state is unavailable.";
                    return false;
                }

                bool stateExisted = false;
                string stateValue = null;
                if (game != null && !string.IsNullOrEmpty(stateKey))
                {
                    stateExisted = game.HasStringGameState(stateKey);
                    if (stateExisted)
                    {
                        stateValue = game.GetStringGameState(stateKey, null);
                    }
                }

                bool deathStateExisted = false;
                bool deathStateValue = false;
                if (game != null && !string.IsNullOrEmpty(deathStateKey))
                {
                    deathStateExisted = game.HasBooleanGameState(deathStateKey);
                    if (deathStateExisted)
                    {
                        deathStateValue = game.GetBooleanGameState(deathStateKey, false);
                    }
                }

                snapshot = new NpcRescueUniqueStateSnapshot(
                    game,
                    exactUnique,
                    hasUniquePart,
                    stateKey,
                    deathStateKey,
                    stateExisted,
                    stateValue,
                    deathStateExisted,
                    deathStateValue,
                    exactUnique != null,
                    exactTriggered);
                return true;
            }
            catch (Exception exception)
            {
                error = "GameUnique state could not be snapshotted: " + exception.Message;
                return false;
            }
        }
    }
}
