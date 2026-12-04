#!/bin/zsh
# Bygger Pinpall (flipperspelet) från det exporterade Xcode-projektet
# atv_build/ och installerar det på Apple TV:n en gång i veckan. Unity körs
# inte: ändringar i spelet kräver en ny export från Unity (Build → tvOS till
# atv_build/) innan de kommer med.
#
# Körs av launchd var 15:e minut mellan 08:03 och 11:48 (se
# install-daily-deploy.sh). På lördagar installeras appen en gång. Blev det
# inget på lördagen (t.ex. för att Apple TV:n inte var på) görs samma försök
# på söndagen; lyckades lördagen görs ingenting på söndagen. Andra dagar
# installeras den bara om den senaste installationen är minst 7 dygn gammal, så att en gratis utvecklarprofil inte går ut. Varje körning
# kontrollerar om datorn kan bygga just nu; annars avslutas den och nästa
# försök görs om 15 minuter.
#
# Alla Apple TV-appar bygger i samma morgonfönster, med två minuters
# mellanrum så att de inte krockar (ett bygge + installation tar 5–15 s;
# Pinpall kan ta flera minuter, då väntar de andra till nästa försök):
#   Pinpall          lör (sön)  :03 :18 :33 :48
#   Visare (omega)   lör (sön)  :05 :20 :35 :50
#   Till stan        lör (sön)  :07 :22 :37 :52
#   Middagsinspo     lör (sön)  :09 :24 :39 :54
#   WhatsOn          lör (sön)  :11 :26 :41 :56
#   TVDash           lör (sön)  :13 :28 :43 :58
# Pågår en annan apps bygge eller installation (dess deploy.lock finns) väntar
# den här till nästa försök.
#
# `--now` bygger och installerar direkt, oavsett tid och när det senast gjordes.

set -u

APP_NAME="Pinpall"
DEVICE_NAME="${PINPALL_DEVICE:-AppleTV}"
WINDOW_START=8        # första timmen då bygget får köras
WINDOW_END=12         # bygget måste starta före denna timme
MAX_AGE_MIN=10080     # måndag–fredag: installera när den senaste är så här gammal (7 dygn)
MIN_BATTERY=10        # på batteri krävs minst så här många procent

REPO="${0:A:h:h}"
SUPPORT="$HOME/Library/Application Support"
STATE_DIR="$SUPPORT/Pinpall"
STAMP="$STATE_DIR/last-deploy"
LOCK="$STATE_DIR/deploy.lock"
DERIVED="$STATE_DIR/build"
OTHER_LOCKS=(Visare TillStan Middagsinspo WhatsOn TVDash)
export PATH="/usr/bin:/bin:/usr/sbin:/sbin"

# Använd Xcode även om xcode-select pekar på Command Line Tools, som saknar
# devicectl.
if [[ -z "${DEVELOPER_DIR:-}" && "$(xcode-select -p 2>/dev/null)" != *Xcode*.app* \
      && -d /Applications/Xcode.app/Contents/Developer ]]; then
    export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer
fi

log() { print -r -- "$(date '+%Y-%m-%d %H:%M:%S') $*"; }

mkdir -p "$STATE_DIR"
today=$(date +%F)

# Provisioneringsprofilen: en gratis utvecklarprofil gäller i 7 dygn från när
# den skapades, inte från bygget, och Xcode återanvänder en profil så länge den
# gäller. Ett bygge kan alltså få en profil som går ut bara några dygn senare.
# Därför läses utgångsdatumet i den byggda appen: går den ut inom
# PROFILE_MARGIN_H timmar (eller finns ingen byggd app) byggs appen oavsett
# veckodag, och en profil som är på väg att gå ut tas bort så att Xcode hämtar
# en ny.
PROFILE_MARGIN_H=48
PROFILES="$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"

# Timmar kvar för profilen i en byggd app, tomt om det inte går att läsa.
profile_hours_left() {
    local plist exp end
    plist=$(security cms -D -i "$1/embedded.mobileprovision" 2>/dev/null) || return 0
    exp=$(print -r -- "$plist" | plutil -extract ExpirationDate raw - 2>/dev/null) || return 0
    end=$(date -j -u -f '%Y-%m-%dT%H:%M:%SZ' "$exp" +%s 2>/dev/null) || return 0
    print $(( (end - $(date +%s)) / 3600 ))
}

# Tar bort Xcodes sparade kopia av profilen i en byggd app.
remove_profile() {
    local uuid
    uuid=$(security cms -D -i "$1/embedded.mobileprovision" 2>/dev/null \
        | plutil -extract UUID raw - 2>/dev/null) || return 0
    [[ -n "$uuid" ]] && find "$PROFILES" -maxdepth 1 -iname "$uuid.mobileprovision" -delete 2>/dev/null
    return 0
}

app="$DERIVED/Build/Products/Release-appletvos/Pinpall.app"
left=$(profile_hours_left "$app")
expiring=0
[[ -z "$left" ]] || (( left < PROFILE_MARGIN_H )) && expiring=1

if [[ "${1:-}" != "--now" ]]; then
    if (( ! expiring )) && [[ -f "$STAMP" ]]; then
        last=$(<"$STAMP")
        case "$(date +%u)" in
            6)  # Lördag: redan gjort i dag?
                [[ "$last" == "$today" ]] && exit 0 ;;
            7)  # Söndag: samma tider igen, men bara om lördagens installation
                # inte blev av (t.ex. för att Apple TV:n inte var på).
                [[ "$last" == "$today" || "$last" == "$(date -v-1d +%F)" ]] && exit 0 ;;
            *)  # Andra dagar: bara om både lördagen och söndagen missades.
                [[ -n "$(find "$STAMP" -mmin -$MAX_AGE_MIN)" ]] && exit 0 ;;
        esac
    fi

    # Inom tidsfönstret? (launchd kör missade körningar direkt efter vila,
    # även utanför fönstret.)
    hour=$((10#$(date +%H)))
    (( hour >= WINDOW_START && hour < WINDOW_END )) || exit 0
fi

# Installerar en annan app på Apple TV:n just nu? Lås äldre än två timmar
# kommer från en körning som dog och räknas inte.
for other in $OTHER_LOCKS; do
    if [[ -d "$SUPPORT/$other/deploy.lock" \
          && -z "$(find "$SUPPORT/$other/deploy.lock" -maxdepth 0 -mmin +120 2>/dev/null)" ]]; then
        log "Väntar: $other byggs eller installeras just nu, försöker igen om 15 minuter."
        exit 0
    fi
done

# Bara en körning åt gången.
if ! mkdir "$LOCK" 2>/dev/null; then
    if [[ -n "$(find "$LOCK" -maxdepth 0 -mmin +120 2>/dev/null)" ]]; then
        rm -rf "$LOCK"; mkdir "$LOCK" || exit 0
    else
        exit 0
    fi
fi
trap 'rm -rf "$LOCK"' EXIT

# Xcode-projektet exporteras från Unity och är inte med i Git.
if [[ ! -d "$REPO/atv_build/Unity-iPhone.xcodeproj" ]]; then
    log "Hoppar över: atv_build/Unity-iPhone.xcodeproj saknas (exportera tvOS-bygget från Unity)."
    exit 0
fi

# Ström: nätadapter, eller tillräckligt med batteri.
batt=$(pmset -g batt)
if [[ "$batt" != *"AC Power"* ]]; then
    pct=$(print -r -- "$batt" | grep -oE '[0-9]+%' | head -1 | tr -d '%')
    if [[ -n "$pct" ]] && (( pct < MIN_BATTERY )); then
        log "Hoppar över: batteriet är på ${pct} % och datorn går inte på nätström."
        exit 0
    fi
fi

# Apple TV:n: parkopplad och nåbar.
devjson=$(mktemp -t pinpall-devices)
trap 'rm -rf "$LOCK" "$devjson"' EXIT
if ! xcrun devicectl list devices --quiet --json-output "$devjson" >/dev/null 2>&1; then
    log "Hoppar över: devicectl kunde inte lista enheter."
    exit 0
fi
udid=$(/usr/bin/python3 -I - "$devjson" "$DEVICE_NAME" <<'EOF'
import json, sys
path, name = sys.argv[1], sys.argv[2]
for d in json.load(open(path))["result"]["devices"]:
    conn = d.get("connectionProperties", {})
    if (d.get("deviceProperties", {}).get("name") == name
            and d.get("hardwareProperties", {}).get("reality") == "physical"
            and conn.get("pairingState") == "paired"
            and conn.get("tunnelState") != "unavailable"):
        print(d["hardwareProperties"]["udid"])
        break
EOF
)
if [[ -z "$udid" ]]; then
    log "Hoppar över: \"$DEVICE_NAME\" är inte nåbar."
    exit 0
fi

log "Bygger $APP_NAME för \"$DEVICE_NAME\" ($udid) från $(git -C "$REPO" rev-parse --short HEAD 2>/dev/null)."

# DEPLOYMENT_POSTPROCESSING + STRIP_INSTALLED_PRODUCT tar bort symboltabellerna
# ur appen (som vid Archive): 109 MB → 78 MB. Symbolerna sparas i .dSYM-filer
# bredvid appen i $DERIVED, så kraschloggar går fortfarande att läsa.
for attempt in 1 2; do
    if ! xcodebuild -project "$REPO/atv_build/Unity-iPhone.xcodeproj" -scheme Unity-iPhone \
            -configuration Release -destination "id=$udid" \
            -derivedDataPath "$DERIVED" -allowProvisioningUpdates \
            DEPLOYMENT_POSTPROCESSING=YES STRIP_INSTALLED_PRODUCT=YES \
            build > "$STATE_DIR/last-build.log" 2>&1; then
        log "Bygget misslyckades, försöker igen om 15 minuter. Se $STATE_DIR/last-build.log"
        grep -E "error:" "$STATE_DIR/last-build.log" | head -5
        exit 1
    fi
    left=$(profile_hours_left "$app")
    if [[ -n "$left" ]] && (( left < PROFILE_MARGIN_H )); then
        if (( attempt == 1 )); then
            log "Profilen går ut om ${left} h, tar bort den så att Xcode hämtar en ny."
            remove_profile "$app"
            continue
        fi
        log "Varning: profilen går fortfarande ut om ${left} h efter nytt bygge."
    fi
    break
done

if ! xcrun devicectl device install app --device "$udid" "$app" > "$STATE_DIR/last-install.log" 2>&1; then
    log "Installationen misslyckades, försöker igen om 15 minuter. Se $STATE_DIR/last-install.log"
    tail -5 "$STATE_DIR/last-install.log"
    exit 1
fi

print -r -- "$today" > "$STAMP"
log "Klart: $APP_NAME är installerad på \"$DEVICE_NAME\"."
