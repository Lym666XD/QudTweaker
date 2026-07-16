#!/bin/zsh
set -euo pipefail

APP_SUPPORT="${QUD_APP_SUPPORT:-$HOME/Library/Application Support/com.FreeholdGames.CavesOfQud}"
APP="${QUD_APP:-$HOME/Library/Application Support/Steam/steamapps/common/Caves of Qud/CoQ.app}"
EXE="$APP/Contents/MacOS/CoQ"
MOD="$APP_SUPPORT/Mods/QudTweaker"
NORMAL_LOCAL="$APP_SUPPORT/Local"
NORMAL_SYNCED="$APP_SUPPORT/Synced"

# This profile structurally exposes only QudTweaker as a user mod. It has its
# own ModSettings and PlayerOptions, while normal synced saves remain visible.
PROFILE="$NORMAL_LOCAL/LaunchProfiles/QudTweakerOnly"
PROFILE_SAVE="$PROFILE/Save"
PROFILE_SHARED="$PROFILE/Shared"
PROFILE_MOD_LINK="$PROFILE_SAVE/Mods/QudTweaker"
PROFILE_RUNTIME_LINK="$PROFILE_SHARED/QudTweaker"
REAL_RUNTIME="$NORMAL_LOCAL/QudTweaker"
PLAYER_OPTIONS="$PROFILE_SHARED/PlayerOptions.json"
MOD_SETTINGS="$PROFILE_SHARED/ModSettings.json"
NORMAL_PLAYER_OPTIONS="$NORMAL_LOCAL/PlayerOptions.json"
JQ="/opt/homebrew/bin/jq"

fail() {
  echo
  echo "ERROR: $1"
  echo
  if [[ -t 0 ]]; then
    read -r "?Press Enter to close."
  fi
  exit 1
}

if [[ ! -x "$EXE" ]]; then
  fail "Caves of Qud executable not found: $EXE"
fi

if [[ ! -d "$MOD" || ! -f "$MOD/manifest.json" ]]; then
  fail "QudTweaker mod directory not found: $MOD"
fi

if [[ ! -x "$JQ" ]]; then
  JQ="$(command -v jq || true)"
fi
if [[ -z "$JQ" || ! -x "$JQ" ]]; then
  fail "jq is required to maintain the isolated PlayerOptions.json."
fi

if /usr/bin/pgrep -x "CoQ" >/dev/null 2>&1; then
  fail "Caves of Qud is already running. Close it before using the isolated launcher."
fi

# Do not allow forwarded arguments to override the isolation paths.
for argument in "$@"; do
  case "${argument:u}" in
    -SAVEPATH|-SHAREDPATH|-SYNCEDPATH)
      fail "Do not pass $argument to the QudTweaker-only launcher."
      ;;
  esac
done

/bin/mkdir -p "$PROFILE_SAVE/Mods" "$PROFILE_SHARED" "$REAL_RUNTIME" "$NORMAL_SYNCED"

if [[ -L "$PROFILE_MOD_LINK" ]]; then
  [[ "$(/usr/bin/readlink "$PROFILE_MOD_LINK")" == "$MOD" ]] \
    || fail "Unexpected mod symlink target: $PROFILE_MOD_LINK"
elif [[ -e "$PROFILE_MOD_LINK" ]]; then
  fail "The isolated mod path exists but is not a symlink: $PROFILE_MOD_LINK"
else
  /bin/ln -s "$MOD" "$PROFILE_MOD_LINK"
fi

# Share QudTweaker's probability config, log, and Hybrid grant state with the
# normal profile so loading the same save does not fork external state.
if [[ -L "$PROFILE_RUNTIME_LINK" ]]; then
  [[ "$(/usr/bin/readlink "$PROFILE_RUNTIME_LINK")" == "$REAL_RUNTIME" ]] \
    || fail "Unexpected QudTweaker runtime symlink target: $PROFILE_RUNTIME_LINK"
elif [[ -e "$PROFILE_RUNTIME_LINK" ]]; then
  fail "The isolated runtime path exists but is not a symlink: $PROFILE_RUNTIME_LINK"
else
  /bin/ln -s "$REAL_RUNTIME" "$PROFILE_RUNTIME_LINK"
fi

# The isolated Options profile persists between launches. Seed it from the
# normal profile once, then force scripting mods to remain allowed.
if [[ ! -f "$PLAYER_OPTIONS" ]]; then
  if [[ -f "$NORMAL_PLAYER_OPTIONS" ]]; then
    /bin/cp "$NORMAL_PLAYER_OPTIONS" "$PLAYER_OPTIONS"
  else
    print -r -- '{"OptionAllowCSMods":"Yes","OptionShowAdvancedOptions":"Yes"}' > "$PLAYER_OPTIONS"
  fi
fi

OPTIONS_TMP="$PLAYER_OPTIONS.tmp.$$"
trap '/bin/rm -f "$OPTIONS_TMP" "$MOD_SETTINGS.tmp.$$"' EXIT INT TERM
"$JQ" \
  '.OptionAllowCSMods = "Yes" | .OptionShowAdvancedOptions = "Yes"' \
  "$PLAYER_OPTIONS" > "$OPTIONS_TMP" \
  || fail "Could not update the isolated PlayerOptions.json."
/bin/mv -f "$OPTIONS_TMP" "$PLAYER_OPTIONS"

# Rebuild this file on every launch. Missing ModSettings entries default to
# enabled in Qud, so structural path isolation and STEAM:NO provide the actual
# exclusivity; this explicit entry makes the intended state auditable.
MOD_SETTINGS_TMP="$MOD_SETTINGS.tmp.$$"
print -r -- '{"Lym_QudTweaker":{"Title":"QudTweaker","Enabled":true}}' > "$MOD_SETTINGS_TMP"
/bin/mv -f "$MOD_SETTINGS_TMP" "$MOD_SETTINGS"

echo "Launching Caves of Qud through Rosetta/x86_64 with only QudTweaker..."
echo
echo "Normal ModSettings.json is not modified."
echo "Steam Workshop mod loading is disabled for this launch."
echo "Existing synced saves remain visible; prefer a new or disposable save."
echo "If a save reports missing mods, do not choose to restart with that save's mod configuration."
echo
echo "Isolated profile: $PROFILE"
echo "Shared QudTweaker runtime data: $REAL_RUNTIME"
echo

cd "$APP/Contents/MacOS"
exec /usr/bin/arch -x86_64 "$EXE" \
  -SAVEPATH "$PROFILE_SAVE" \
  -SHAREDPATH "$PROFILE_SHARED" \
  -SYNCEDPATH "$NORMAL_SYNCED" \
  STEAM:NO \
  "$@"
