#!/usr/bin/env bash
set -euo pipefail

export PATH="/opt/homebrew/bin:/opt/homebrew/opt/postgresql@17/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin:/usr/local/share/dotnet:$HOME/.dotnet/tools:$PATH"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT_PATH="$REPO_ROOT/TechnicalService/TechnicalService.csproj"
BASE_URL="${DAY5_VERIFY_URL:-http://127.0.0.1:5087}"
DEV_PASS="${DAY5_DEV_PASS:-DevPass123!}"

TEST_SERIALS_SQL="'SN-DAY5-001','SN-DAY5-UPDATED'"
TEST_CUSTOMER_PHONE="05990000501"
SEED_SERIALS_SQL="'SN-IP14-2026-0001','SN-TP14-2026-0002','SN-MBA-2026-0003'"
SEED_PHONES_SQL="'05321000001','05331000002','05351000003'"

TMP_DIR="$(mktemp -d)"
SERVER_PID=""
PASS_COUNT=0
FAIL_COUNT=0

# Parse DB connection settings silently from .NET User Secrets without echoing secrets.
DB_CONN_STR=""
DB_HOST="localhost"
DB_PORT="5432"
DB_NAME="technical_service_dev"
DB_USER="technical_service_dev_owner"
DB_PASSWORD=""

load_db_config() {
    local conn_line
    conn_line="$(dotnet user-secrets list --project "$PROJECT_PATH" | grep '^ConnectionStrings:DefaultConnection =' | sed 's/^ConnectionStrings:DefaultConnection = //')"
    if [[ -z "$conn_line" ]]; then
        echo "[FAIL] ConnectionStrings:DefaultConnection user-secret bulunamadı." >&2
        exit 1
    fi

    DB_CONN_STR="$conn_line"

    local IFS=';'
    local pair key val
    for pair in $conn_line; do
        key="${pair%%=*}"
        val="${pair#*=}"
        case "$key" in
            Host|Server) DB_HOST="$val" ;;
            Port) DB_PORT="$val" ;;
            Database) DB_NAME="$val" ;;
            Username|User\ Id|UID) DB_USER="$val" ;;
            Password|PWD) DB_PASSWORD="$val" ;;
        esac
    done

    if [[ -z "$DB_PASSWORD" ]]; then
        echo "[FAIL] DefaultConnection içinde veritabanı parolası bulunamadı." >&2
        exit 1
    fi
}

run_psql_scalar() {
    local sql="$1"
    PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 -tA -c "$sql"
}

reset_test_records() {
    if [[ -n "${DB_PASSWORD:-}" ]]; then
        PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 -q -c "
            DELETE FROM \"Devices\"
            WHERE \"SerialNumber\" IN ($TEST_SERIALS_SQL)
               OR \"Model\" LIKE 'Gun5Test%'
               OR \"CustomerId\" IN (SELECT \"Id\" FROM \"Customers\" WHERE \"Phone\" = '$TEST_CUSTOMER_PHONE');
            DELETE FROM \"Customers\" WHERE \"Phone\" = '$TEST_CUSTOMER_PHONE';
            UPDATE \"Devices\" SET \"IsActive\" = true WHERE \"SerialNumber\" IN ($SEED_SERIALS_SQL);
            UPDATE \"Customers\" SET \"IsActive\" = true WHERE \"Phone\" IN ($SEED_PHONES_SQL);
        " >/dev/null 2>&1 || true
    fi
}

cleanup() {
    local exit_code=$?

    if [[ -n "${SERVER_PID:-}" ]] && kill -0 "$SERVER_PID" 2>/dev/null; then
        kill "$SERVER_PID" 2>/dev/null || true
        for _ in $(seq 1 20); do
            if ! kill -0 "$SERVER_PID" 2>/dev/null; then
                break
            fi
            sleep 0.2
        done
        if kill -0 "$SERVER_PID" 2>/dev/null; then
            kill -9 "$SERVER_PID" 2>/dev/null || true
        fi
        wait "$SERVER_PID" 2>/dev/null || true
    fi

    reset_test_records

    if [[ -n "${TMP_DIR:-}" && -d "$TMP_DIR" ]]; then
        rm -rf "$TMP_DIR"
    fi

    exit "$exit_code"
}
trap cleanup EXIT

fail() {
    echo "[FAIL] $1" >&2
    FAIL_COUNT=$((FAIL_COUNT + 1))
    exit 1
}

pass() {
    echo "[PASS] $1"
    PASS_COUNT=$((PASS_COUNT + 1))
}

assert_eq() {
    local actual="$1"
    local expected="$2"
    local msg="$3"
    if [[ "$actual" != "$expected" ]]; then
        fail "$msg (beklenen: '$expected', gözlenen: '$actual')"
    fi
}

assert_contains() {
    local haystack="$1"
    local needle="$2"
    local msg="$3"
    if [[ "$haystack" != *"$needle"* ]]; then
        fail "$msg (aranan: '$needle', gözlenen: '$haystack')"
    fi
}

get_header() {
    local header_file="$1"
    local header_name="$2"
    grep -i "^${header_name}:" "$header_file" | head -n 1 | sed -E 's/^[^:]+:[[:space:]]*//' | tr -d '\r' || true
}

extract_antiforgery_token() {
    local html_file="$1"
    local token
    token="$(grep -oE 'name="__RequestVerificationToken"[^>]*value="[^"]+"' "$html_file" | head -n 1 | sed -E 's/.*value="([^"]+)".*/\1/' || true)"
    if [[ -z "$token" ]]; then
        token="$(grep -oE 'value="[^"]+"[^>]*name="__RequestVerificationToken"' "$html_file" | head -n 1 | sed -E 's/.*value="([^"]+)".*/\1/' || true)"
    fi
    if [[ -z "$token" ]]; then
        fail "HTML yanıtından __RequestVerificationToken çıkarılamadı ($html_file)."
    fi
    printf '%s' "$token"
}

http_get() {
    local url="$1"
    local cookie_jar="$2"
    local hdr_file="$3"
    local body_file="$4"
    local curl_args=(-sS -D "$hdr_file" -o "$body_file" -w "%{http_code}")
    if [[ -n "$cookie_jar" ]]; then
        curl_args+=(-b "$cookie_jar" -c "$cookie_jar")
    fi
    curl "${curl_args[@]}" "$url"
}

resolve_url() {
    local location="$1"
    if [[ "$location" == http://* || "$location" == https://* ]]; then
        printf '%s' "$location"
    else
        printf '%s%s' "$BASE_URL" "$location"
    fi
}

login_user() {
    local email="$1"
    local password="$2"
    local cookie_jar="$3"
    local hdr_file="$4"
    local body_file="$5"

    local get_hdr="$TMP_DIR/login_get.hdr"
    local get_body="$TMP_DIR/login_get.html"
    local get_status
    get_status="$(http_get "$BASE_URL/Account/Login" "$cookie_jar" "$get_hdr" "$get_body")"
    assert_eq "$get_status" "200" "GET /Account/Login ($email için token alma)"

    local token
    token="$(extract_antiforgery_token "$get_body")"

    curl -sS -D "$hdr_file" -o "$body_file" -w "%{http_code}" \
        -b "$cookie_jar" -c "$cookie_jar" \
        -X POST "$BASE_URL/Account/Login" \
        --data-urlencode "Email=$email" \
        --data-urlencode "Password=$password" \
        --data-urlencode "RememberMe=false" \
        --data-urlencode "__RequestVerificationToken=$token"
}

get_home_csrf_token() {
    local cookie_jar="$1"
    local tag="$2"
    local hdr="$TMP_DIR/csrf_${tag}.hdr"
    local body="$TMP_DIR/csrf_${tag}.html"
    local status
    status="$(http_get "$BASE_URL/" "$cookie_jar" "$hdr" "$body")"
    assert_eq "$status" "200" "GET / ($tag için CSRF token alma)"
    extract_antiforgery_token "$body"
}

echo "=== Gün 5 Cihaz Yönetimi Backend Doğrulaması (Görünümsüz — Canlı HTTP + Controller/Service Entegrasyonu) ==="
load_db_config

# Pre-clean any leftover test records and restore seed records' active status.
reset_test_records

SEED_CUSTOMER_ID="$(run_psql_scalar "SELECT \"Id\" FROM \"Customers\" WHERE \"Phone\" = '05321000001';")"
SEED_CUSTOMER2_ID="$(run_psql_scalar "SELECT \"Id\" FROM \"Customers\" WHERE \"Phone\" = '05331000002';")"
SEED_DEVICE_ID="$(run_psql_scalar "SELECT \"Id\" FROM \"Devices\" WHERE \"SerialNumber\" = 'SN-IP14-2026-0001';")"

if [[ -z "$SEED_CUSTOMER_ID" || -z "$SEED_CUSTOMER2_ID" || -z "$SEED_DEVICE_ID" ]]; then
    fail "Seed müşteri veya cihaz kayıtları veritabanında bulunamadı. Önce --seed çalıştırın."
fi

# Start TechnicalService on dedicated local HTTP port.
ASPNETCORE_ENVIRONMENT=Development \
    dotnet run --project "$PROJECT_PATH" --no-build --no-launch-profile --urls "$BASE_URL" \
    >"$TMP_DIR/server.log" 2>&1 &
SERVER_PID=$!

READY=0
for _ in $(seq 1 60); do
    if ! kill -0 "$SERVER_PID" 2>/dev/null; then
        echo "--- Sunucu günlüğü ---" >&2
        cat "$TMP_DIR/server.log" >&2 || true
        fail "TechnicalService sunucusu başlatılırken sonlandı."
    fi
    code="$(curl -s -o /dev/null -w "%{http_code}" "$BASE_URL/Account/Login" || true)"
    if [[ "$code" == "200" ]]; then
        READY=1
        break
    fi
    sleep 0.5
done

if [[ "$READY" != "1" ]]; then
    echo "--- Sunucu günlüğü ---" >&2
    cat "$TMP_DIR/server.log" >&2 || true
    fail "$BASE_URL/Account/Login 30 saniye içinde HTTP 200 dönmedi."
fi

echo "--- Bölüm A: Canlı HTTP (Kestrel + Middleware + PostgreSQL) ---"

# ------------------------------------------------------------------------------
# Senaryo 1: Oturumsuz erişim koruması
# ------------------------------------------------------------------------------
s1_idx_code="$(http_get "$BASE_URL/Devices" "" "$TMP_DIR/s1_idx.hdr" "$TMP_DIR/s1_idx.body")"
s1_idx_loc="$(get_header "$TMP_DIR/s1_idx.hdr" "Location")"
assert_eq "$s1_idx_code" "302" "Senaryo 1: Oturumsuz GET /Devices HTTP 302 dönmeli"
assert_contains "$s1_idx_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET /Devices /Account/Login adresine yönlendirmeli"

s1_create_code="$(http_get "$BASE_URL/Devices/Create" "" "$TMP_DIR/s1_create.hdr" "$TMP_DIR/s1_create.body")"
s1_create_loc="$(get_header "$TMP_DIR/s1_create.hdr" "Location")"
assert_eq "$s1_create_code" "302" "Senaryo 1: Oturumsuz GET /Devices/Create HTTP 302 dönmeli"
assert_contains "$s1_create_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET /Devices/Create /Account/Login adresine yönlendirmeli"

s1_det_code="$(http_get "$BASE_URL/Devices/Details/1" "" "$TMP_DIR/s1_det.hdr" "$TMP_DIR/s1_det.body")"
s1_det_loc="$(get_header "$TMP_DIR/s1_det.hdr" "Location")"
assert_eq "$s1_det_code" "302" "Senaryo 1: Oturumsuz GET /Devices/Details/1 HTTP 302 dönmeli"
assert_contains "$s1_det_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET /Devices/Details/1 /Account/Login adresine yönlendirmeli"

pass "Senaryo 1 — Oturumsuz erişim koruması (GET /Devices, /Devices/Create, /Devices/Details/1 -> 302 /Account/Login)"

# ------------------------------------------------------------------------------
# Senaryo 2: Rol bazlı yetkilendirme — K9 (Technician reddi)
# ------------------------------------------------------------------------------
TECH_COOKIES="$TMP_DIR/tech.cookies"
s2_login_code="$(login_user "teknisyen@technicalservice.local" "$DEV_PASS" "$TECH_COOKIES" "$TMP_DIR/s2_login.hdr" "$TMP_DIR/s2_login.body")"
assert_eq "$s2_login_code" "302" "Senaryo 2: Technician girişi HTTP 302 dönmeli"

s2_get_code="$(http_get "$BASE_URL/Devices" "$TECH_COOKIES" "$TMP_DIR/s2_get.hdr" "$TMP_DIR/s2_get.body")"
s2_get_loc="$(get_header "$TMP_DIR/s2_get.hdr" "Location")"
assert_eq "$s2_get_code" "302" "Senaryo 2: Technician GET /Devices HTTP 302 dönmeli"
assert_contains "$s2_get_loc" "/Account/AccessDenied" "Senaryo 2: Technician GET /Devices /Account/AccessDenied adresine yönlendirmeli"

s2_get_denied="$(http_get "$(resolve_url "$s2_get_loc")" "$TECH_COOKIES" "$TMP_DIR/s2_get_denied.hdr" "$TMP_DIR/s2_get_denied.body")"
assert_eq "$s2_get_denied" "403" "Senaryo 2: Technician /Account/AccessDenied HTTP 403 dönmeli"

s2_tech_token="$(get_home_csrf_token "$TECH_COOKIES" "s2_tech")"
s2_post_code="$(curl -sS -D "$TMP_DIR/s2_post.hdr" -o "$TMP_DIR/s2_post.body" -w "%{http_code}" \
    -b "$TECH_COOKIES" -c "$TECH_COOKIES" \
    -X POST "$BASE_URL/Devices/Create" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Samsung" \
    --data-urlencode "Model=Gun5Test Yetkisiz" \
    --data-urlencode "SerialNumber=SN-DAY5-TECH" \
    --data-urlencode "__RequestVerificationToken=$s2_tech_token")"
s2_post_loc="$(get_header "$TMP_DIR/s2_post.hdr" "Location")"
assert_eq "$s2_post_code" "302" "Senaryo 2: Technician POST /Devices/Create HTTP 302 dönmeli"
assert_contains "$s2_post_loc" "/Account/AccessDenied" "Senaryo 2: Technician POST /Devices/Create /Account/AccessDenied adresine yönlendirmeli"

s2_post_denied="$(http_get "$(resolve_url "$s2_post_loc")" "$TECH_COOKIES" "$TMP_DIR/s2_post_denied.hdr" "$TMP_DIR/s2_post_denied.body")"
assert_eq "$s2_post_denied" "403" "Senaryo 2: Technician POST sonrası /Account/AccessDenied HTTP 403 dönmeli"

pass "Senaryo 2 — Rol bazlı yetkilendirme K9 (Technician GET /Devices -> 302 -> 403, geçerli CSRF ile POST /Devices/Create -> 302 -> 403)"

# ------------------------------------------------------------------------------
# Senaryo 3: Antiforgery zorunluluğu (Advisor tokensiz POST -> 400)
# ------------------------------------------------------------------------------
ADVISOR_COOKIES="$TMP_DIR/advisor.cookies"
s3_login_code="$(login_user "danisman@technicalservice.local" "$DEV_PASS" "$ADVISOR_COOKIES" "$TMP_DIR/s3_login.hdr" "$TMP_DIR/s3_login.body")"
assert_eq "$s3_login_code" "302" "Senaryo 3: Advisor girişi HTTP 302 dönmeli"

s3_create_code="$(curl -sS -D "$TMP_DIR/s3_create.hdr" -o "$TMP_DIR/s3_create.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Create" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Samsung" \
    --data-urlencode "Model=Gun5Test NoToken")"
assert_eq "$s3_create_code" "400" "Senaryo 3: Tokensiz POST /Devices/Create HTTP 400 dönmeli"

s3_edit_code="$(curl -sS -D "$TMP_DIR/s3_edit.hdr" -o "$TMP_DIR/s3_edit.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Edit/1" \
    --data-urlencode "Id=1" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Samsung" \
    --data-urlencode "Model=Gun5Test NoToken")"
assert_eq "$s3_edit_code" "400" "Senaryo 3: Tokensiz POST /Devices/Edit/1 HTTP 400 dönmeli"

s3_deact_code="$(curl -sS -D "$TMP_DIR/s3_deact.hdr" -o "$TMP_DIR/s3_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Deactivate/1")"
assert_eq "$s3_deact_code" "400" "Senaryo 3: Tokensiz POST /Devices/Deactivate/1 HTTP 400 dönmeli"

s3_act_code="$(curl -sS -D "$TMP_DIR/s3_act.hdr" -o "$TMP_DIR/s3_act.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Activate/1")"
assert_eq "$s3_act_code" "400" "Senaryo 3: Tokensiz POST /Devices/Activate/1 HTTP 400 dönmeli"

pass "Senaryo 3 — Antiforgery zorunluluğu (Advisor tokensiz POST Create/Edit/Deactivate/Activate -> tümü HTTP 400)"

# ------------------------------------------------------------------------------
# Senaryo 4: Müşteri -> Cihaz akışı ve geçerli cihaz oluşturma (seri numaralı & seri numarasız)
# ------------------------------------------------------------------------------
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s4_create1")"
s4_d1_code="$(curl -sS -D "$TMP_DIR/s4_d1.hdr" -o "$TMP_DIR/s4_d1.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Create" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Samsung" \
    --data-urlencode "Model=Gun5Test Tab S9" \
    --data-urlencode "SerialNumber=SN-DAY5-001" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s4_d1_loc="$(get_header "$TMP_DIR/s4_d1.hdr" "Location")"
assert_eq "$s4_d1_code" "302" "Senaryo 4: Geçerli POST /Devices/Create (1. cihaz) HTTP 302 dönmeli"
assert_contains "$s4_d1_loc" "/Devices/Details/" "Senaryo 4: 1. cihaz oluşturma /Devices/Details/{id} adresine yönlendirmeli"

DEV_ID1="${s4_d1_loc##*/}"
s4_d1_db="$(run_psql_scalar "SELECT \"CustomerId\" || '|' || \"DeviceType\" || '|' || \"Brand\" || '|' || \"Model\" || '|' || COALESCE(\"SerialNumber\", '<NULL>') || '|' || CASE WHEN \"IsActive\" THEN 't' ELSE 'f' END FROM \"Devices\" WHERE \"Id\" = $DEV_ID1;")"
assert_eq "$s4_d1_db" "$SEED_CUSTOMER_ID|Tablet|Samsung|Gun5Test Tab S9|SN-DAY5-001|t" "Senaryo 4: 1. cihaz PostgreSQL'de doğru müşteri ve alanlarla kaydedilmeli"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s4_create2")"
s4_d2_code="$(curl -sS -D "$TMP_DIR/s4_d2.hdr" -o "$TMP_DIR/s4_d2.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Create" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Apple" \
    --data-urlencode "Model=Gun5Test NoSerial 1" \
    --data-urlencode "SerialNumber=" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s4_d2_loc="$(get_header "$TMP_DIR/s4_d2.hdr" "Location")"
assert_eq "$s4_d2_code" "302" "Senaryo 4: Seri numarasız 2. cihaz POST /Devices/Create HTTP 302 dönmeli"
assert_contains "$s4_d2_loc" "/Devices/Details/" "Senaryo 4: 2. cihaz /Devices/Details/{id} adresine yönlendirmeli"
DEV_ID2="${s4_d2_loc##*/}"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s4_create3")"
s4_d3_code="$(curl -sS -D "$TMP_DIR/s4_d3.hdr" -o "$TMP_DIR/s4_d3.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Create" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Lenovo" \
    --data-urlencode "Model=Gun5Test NoSerial 2" \
    --data-urlencode "SerialNumber=   " \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s4_d3_loc="$(get_header "$TMP_DIR/s4_d3.hdr" "Location")"
assert_eq "$s4_d3_code" "302" "Senaryo 4: Yalnızca boşluk seri numaralı 3. cihaz POST /Devices/Create HTTP 302 dönmeli"
assert_contains "$s4_d3_loc" "/Devices/Details/" "Senaryo 4: 3. cihaz /Devices/Details/{id} adresine yönlendirmeli"
DEV_ID3="${s4_d3_loc##*/}"

s4_null_serials="$(run_psql_scalar "SELECT COUNT(*) FROM \"Devices\" WHERE \"Id\" IN ($DEV_ID2, $DEV_ID3) AND \"SerialNumber\" IS NULL;")"
assert_eq "$s4_null_serials" "2" "Senaryo 4: Boş/boşluklu seri numaralı iki cihaz da PostgreSQL'de SerialNumber IS NULL olmalı (IX_Devices_SerialNumber çakışmasız)"

pass "Senaryo 4 — Müşteri -> Cihaz akışı ve geçerli cihaz oluşturma (id=$DEV_ID1 SN-DAY5-001, id=$DEV_ID2 & id=$DEV_ID3 SerialNumber IS NULL çakışmasız)"

# ------------------------------------------------------------------------------
# Senaryo 5: Canlı HTTP ile geçerli düzenleme + 400/404 kontrolleri
# ------------------------------------------------------------------------------
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s5_edit")"
s5_edit_code="$(curl -sS -D "$TMP_DIR/s5_edit.hdr" -o "$TMP_DIR/s5_edit.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Edit/$DEV_ID1" \
    --data-urlencode "Id=$DEV_ID1" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER2_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Samsung" \
    --data-urlencode "Model=Gun5Test Tab S9 Pro" \
    --data-urlencode "SerialNumber=SN-DAY5-UPDATED" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s5_edit_loc="$(get_header "$TMP_DIR/s5_edit.hdr" "Location")"
assert_eq "$s5_edit_code" "302" "Senaryo 5: Geçerli POST /Devices/Edit/$DEV_ID1 HTTP 302 dönmeli"
assert_eq "$s5_edit_loc" "/Devices/Details/$DEV_ID1" "Senaryo 5: Edit sonrası /Devices/Details/$DEV_ID1 yönlendirmesi beklenir"

s5_edit_db="$(run_psql_scalar "SELECT \"CustomerId\" || '|' || \"Model\" || '|' || COALESCE(\"SerialNumber\", '<NULL>') || '|' || CASE WHEN \"IsActive\" THEN 't' ELSE 'f' END FROM \"Devices\" WHERE \"Id\" = $DEV_ID1;")"
assert_eq "$s5_edit_db" "$SEED_CUSTOMER2_ID|Gun5Test Tab S9 Pro|SN-DAY5-UPDATED|t" "Senaryo 5: Edit sonrası PostgreSQL alanları güncellenmiş ve IsActive=t korunmuş olmalı"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s5_mismatch")"
s5_mismatch_code="$(curl -sS -D "$TMP_DIR/s5_mismatch.hdr" -o "$TMP_DIR/s5_mismatch.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Edit/$DEV_ID1" \
    --data-urlencode "Id=999999" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER2_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Samsung" \
    --data-urlencode "Model=Gun5Test Tab S9 Pro" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s5_mismatch_code" "400" "Senaryo 5: Rota/model Id uyuşmazlığı HTTP 400 dönmeli"

s5_404_det="$(http_get "$BASE_URL/Devices/Details/999999" "$ADVISOR_COOKIES" "$TMP_DIR/s5_404_det.hdr" "$TMP_DIR/s5_404_det.body")"
assert_eq "$s5_404_det" "404" "Senaryo 5: GET /Devices/Details/999999 HTTP 404 dönmeli"

s5_404_edit_get="$(http_get "$BASE_URL/Devices/Edit/999999" "$ADVISOR_COOKIES" "$TMP_DIR/s5_404_edit_get.hdr" "$TMP_DIR/s5_404_edit_get.body")"
assert_eq "$s5_404_edit_get" "404" "Senaryo 5: GET /Devices/Edit/999999 HTTP 404 dönmeli"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s5_404_post")"
s5_404_edit_post="$(curl -sS -D "$TMP_DIR/s5_404_edit_post.hdr" -o "$TMP_DIR/s5_404_edit_post.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Edit/999999" \
    --data-urlencode "Id=999999" \
    --data-urlencode "CustomerId=$SEED_CUSTOMER2_ID" \
    --data-urlencode "DeviceType=Tablet" \
    --data-urlencode "Brand=Samsung" \
    --data-urlencode "Model=Gun5Test Olmayan" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s5_404_edit_post" "404" "Senaryo 5: POST /Devices/Edit/999999 HTTP 404 dönmeli"

s5_404_deact="$(curl -sS -D "$TMP_DIR/s5_404_deact.hdr" -o "$TMP_DIR/s5_404_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Deactivate/999999" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s5_404_deact" "404" "Senaryo 5: POST /Devices/Deactivate/999999 HTTP 404 dönmeli"

pass "Senaryo 5 — Canlı HTTP geçerli düzenleme + 400/404 kontrolleri (Edit id=$DEV_ID1 -> 302, Id uyuşmazlığı -> 400, Details/Edit/Deactivate 999999 -> 404)"

# ------------------------------------------------------------------------------
# Senaryo 6: Pasifleştirme, aktifleştirme, returnUrl güvenliği ve K3 silme kuralı
# ------------------------------------------------------------------------------
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_deact")"
s6_deact_code="$(curl -sS -D "$TMP_DIR/s6_deact.hdr" -o "$TMP_DIR/s6_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Deactivate/$DEV_ID1" \
    --data-urlencode "returnUrl=/Devices?isActive=false" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s6_deact_loc="$(get_header "$TMP_DIR/s6_deact.hdr" "Location")"
assert_eq "$s6_deact_code" "302" "Senaryo 6: POST /Devices/Deactivate/$DEV_ID1 HTTP 302 dönmeli"
assert_eq "$s6_deact_loc" "/Devices?isActive=false" "Senaryo 6: Yerel returnUrl korunmalı"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Devices\" WHERE \"Id\" = $DEV_ID1;")" "f" "Senaryo 6: id=$DEV_ID1 PostgreSQL'de IsActive=f olmalı"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_act")"
s6_act_code="$(curl -sS -D "$TMP_DIR/s6_act.hdr" -o "$TMP_DIR/s6_act.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Activate/$DEV_ID1" \
    --data-urlencode "returnUrl=https://evil.example" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s6_act_loc="$(get_header "$TMP_DIR/s6_act.hdr" "Location")"
assert_eq "$s6_act_code" "302" "Senaryo 6: POST /Devices/Activate/$DEV_ID1 HTTP 302 dönmeli"
assert_eq "$s6_act_loc" "/Devices/Details/$DEV_ID1" "Senaryo 6: Dış returnUrl (open redirect) reddedilip /Devices/Details/$DEV_ID1 adresine dönülmeli"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Devices\" WHERE \"Id\" = $DEV_ID1;")" "t" "Senaryo 6: id=$DEV_ID1 PostgreSQL'de IsActive=t olmalı"

# K3: Seed cihaz (bağlı ServiceOrders kaydı olan) pasifleştirilebilir, bağlı servis kayıtları korunur
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_seed_deact")"
s6_seed_deact_code="$(curl -sS -D "$TMP_DIR/s6_seed_deact.hdr" -o "$TMP_DIR/s6_seed_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Deactivate/$SEED_DEVICE_ID" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s6_seed_deact_code" "302" "Senaryo 6: Seed cihaz pasifleştirme HTTP 302 dönmeli"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Devices\" WHERE \"Id\" = $SEED_DEVICE_ID;")" "f" "Senaryo 6: Seed cihaz pasifleştirme sonrası IsActive=f olmalı"

s6_seed_orders="$(run_psql_scalar "SELECT COUNT(*) FROM \"ServiceOrders\" WHERE \"DeviceId\" = $SEED_DEVICE_ID;")"
if [[ "$s6_seed_orders" -lt 1 ]]; then
    fail "Senaryo 6: Seed cihaz pasifleştirildikten sonra bağlı ServiceOrders sayısı >= 1 olmalı (gözlenen: $s6_seed_orders)"
fi

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_seed_act")"
s6_seed_act_code="$(curl -sS -D "$TMP_DIR/s6_seed_act.hdr" -o "$TMP_DIR/s6_seed_act.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Devices/Activate/$SEED_DEVICE_ID" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s6_seed_act_code" "302" "Senaryo 6: Seed cihaz aktifleştirme HTTP 302 dönmeli"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Devices\" WHERE \"Id\" = $SEED_DEVICE_ID;")" "t" "Senaryo 6: Seed cihaz aktifleştirme sonrası IsActive=t olmalı"

pass "Senaryo 6 — Pasifleştirme/aktifleştirme, returnUrl open-redirect koruması ve K3 silme kuralı (seed device id=$SEED_DEVICE_ID pasif->aktif, bağlı ServiceOrders=$s6_seed_orders)"

# ------------------------------------------------------------------------------
# Senaryo 7: Canlı HTTP ile pasif müşteriye GET /Devices/Create?customerId={id} engeli
# ------------------------------------------------------------------------------
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s7_cust_create")"
s7_cust_code="$(curl -sS -D "$TMP_DIR/s7_cust.hdr" -o "$TMP_DIR/s7_cust.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Create" \
    --data-urlencode "FirstName=Pasif" \
    --data-urlencode "LastName=Müşteri" \
    --data-urlencode "Phone=$TEST_CUSTOMER_PHONE" \
    --data-urlencode "Email=gun5.passive@example.com" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s7_cust_loc="$(get_header "$TMP_DIR/s7_cust.hdr" "Location")"
assert_eq "$s7_cust_code" "302" "Senaryo 7: Geçici test müşterisi oluşturma HTTP 302 dönmeli"
assert_contains "$s7_cust_loc" "/Customers/Details/" "Senaryo 7: Geçici müşteri /Customers/Details/{id} adresine yönlendirmeli"
PASSIVE_CUST_ID="${s7_cust_loc##*/}"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s7_cust_deact")"
s7_deact_code="$(curl -sS -D "$TMP_DIR/s7_deact.hdr" -o "$TMP_DIR/s7_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Deactivate/$PASSIVE_CUST_ID" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s7_deact_code" "302" "Senaryo 7: Geçici test müşterisi pasifleştirme HTTP 302 dönmeli"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Customers\" WHERE \"Id\" = $PASSIVE_CUST_ID;")" "f" "Senaryo 7: Test müşterisi PostgreSQL'de IsActive=f olmalı"

s7_passive_get="$(http_get "$BASE_URL/Devices/Create?customerId=$PASSIVE_CUST_ID" "$ADVISOR_COOKIES" "$TMP_DIR/s7_passive_get.hdr" "$TMP_DIR/s7_passive_get.body")"
s7_passive_loc="$(get_header "$TMP_DIR/s7_passive_get.hdr" "Location")"
assert_eq "$s7_passive_get" "302" "Senaryo 7: Pasif müşteriye GET /Devices/Create?customerId=$PASSIVE_CUST_ID HTTP 302 dönmeli"
assert_contains "$s7_passive_loc" "/Customers/Details/$PASSIVE_CUST_ID" "Senaryo 7: Pasif müşteri engeli /Customers/Details/$PASSIVE_CUST_ID adresine yönlendirmeli"

s7_missing_get="$(http_get "$BASE_URL/Devices/Create?customerId=999999" "$ADVISOR_COOKIES" "$TMP_DIR/s7_missing_get.hdr" "$TMP_DIR/s7_missing_get.body")"
assert_eq "$s7_missing_get" "404" "Senaryo 7: Olmayan müşteri GET /Devices/Create?customerId=999999 HTTP 404 dönmeli"

pass "Senaryo 7 — Pasif müşteriye GET /Devices/Create?customerId={id} engeli (-> 302 /Customers/Details/$PASSIVE_CUST_ID) ve olmayan müşteri (-> 404)"

# ------------------------------------------------------------------------------
# Bölüm B: Doğrudan Controller + ViewModel + Service + PostgreSQL Entegrasyonu
# ------------------------------------------------------------------------------
echo "--- Bölüm B: Doğrudan Controller + ViewModel + Service + PostgreSQL Entegrasyonu ---"

HARNESS_DIR="$TMP_DIR/Day5Verifier"
mkdir -p "$HARNESS_DIR"

cat > "$HARNESS_DIR/Day5Verifier.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$PROJECT_PATH" />
  </ItemGroup>
</Project>
EOF

cat > "$HARNESS_DIR/Program.cs" <<'EOF'
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using TechnicalService.Controllers;
using TechnicalService.Data;
using TechnicalService.Services.Devices;
using TechnicalService.ViewModels.Devices;

var connStr = Environment.GetEnvironmentVariable("DAY5_TEST_CONN")
    ?? throw new InvalidOperationException("DAY5_TEST_CONN eksik.");
var devId1 = int.Parse(Environment.GetEnvironmentVariable("DAY5_DEV_ID1")
    ?? throw new InvalidOperationException("DAY5_DEV_ID1 eksik."));
var devId2 = int.Parse(Environment.GetEnvironmentVariable("DAY5_DEV_ID2")
    ?? throw new InvalidOperationException("DAY5_DEV_ID2 eksik."));
var seedCustId = int.Parse(Environment.GetEnvironmentVariable("DAY5_SEED_CUST_ID")
    ?? throw new InvalidOperationException("DAY5_SEED_CUST_ID eksik."));
var seedCust2Id = int.Parse(Environment.GetEnvironmentVariable("DAY5_SEED_CUST2_ID")
    ?? throw new InvalidOperationException("DAY5_SEED_CUST2_ID eksik."));
var seedDevId = int.Parse(Environment.GetEnvironmentVariable("DAY5_SEED_DEV_ID")
    ?? throw new InvalidOperationException("DAY5_SEED_DEV_ID eksik."));
var passiveCustId = int.Parse(Environment.GetEnvironmentVariable("DAY5_PASSIVE_CUST_ID")
    ?? throw new InvalidOperationException("DAY5_PASSIVE_CUST_ID eksik."));

var options = new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseNpgsql(connStr)
    .Options;

await using var db = new ApplicationDbContext(options);
var service = new DeviceService(db);

DevicesController CreateController()
{
    var httpContext = new DefaultHttpContext();
    var controller = new DevicesController(service)
    {
        ControllerContext = new ControllerContext { HttpContext = httpContext },
        TempData = new TempDataDictionary(httpContext, new DummyTempDataProvider()),
        Url = new SimpleUrlHelper()
    };
    return controller;
}

static void ValidateIntoModelState(Controller controller, object model)
{
    controller.ModelState.Clear();
    var results = new List<ValidationResult>();
    Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
    foreach (var r in results)
    {
        var members = r.MemberNames.Any() ? r.MemberNames : new[] { string.Empty };
        foreach (var member in members)
        {
            controller.ModelState.AddModelError(member, r.ErrorMessage ?? "Doğrulama hatası.");
        }
    }
}

static void AssertTrue(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException($"[FAIL] {message}");
    }
}

// -----------------------------------------------------------------------------
// Senaryo 8: Olmayan ve pasif müşteriye cihaz bağlamanın engellenmesi (K3)
// -----------------------------------------------------------------------------
var initialCount = await db.Devices.CountAsync();
var invalidCustomerCases = new (string Label, CreateDeviceViewModel Model)[]
{
    (
        "olmayan müşteri (CustomerId=999999)",
        new CreateDeviceViewModel
        {
            CustomerId = 999999,
            DeviceType = "Akıllı Telefon",
            Brand = "Xiaomi",
            Model = "Gun5Test OlmayanMusteri",
            SerialNumber = "SN-DAY5-NO-CUST"
        }
    ),
    (
        $"pasif müşteri (CustomerId={passiveCustId})",
        new CreateDeviceViewModel
        {
            CustomerId = passiveCustId,
            DeviceType = "Akıllı Telefon",
            Brand = "Xiaomi",
            Model = "Gun5Test PasifMusteri",
            SerialNumber = "SN-DAY5-PASSIVE-CUST"
        }
    )
};

foreach (var (label, model) in invalidCustomerCases)
{
    var controller = CreateController();
    ValidateIntoModelState(controller, model);
    var actionResult = await controller.Create(model);

    var viewResult = actionResult as ViewResult;
    AssertTrue(viewResult is not null, $"Senaryo 8 ({label}): ViewResult bekleniyordu.");
    AssertTrue(!controller.ModelState.IsValid, $"Senaryo 8 ({label}): ModelState geçersiz olmalı.");
    AssertTrue(
        controller.ModelState.ContainsKey(nameof(CreateDeviceViewModel.CustomerId))
        && controller.ModelState[nameof(CreateDeviceViewModel.CustomerId)]!.Errors.Count > 0,
        $"Senaryo 8 ({label}): CustomerId alanında doğrulama hatası bekleniyordu.");

    var returned = viewResult!.Model as CreateDeviceViewModel;
    AssertTrue(returned is not null, $"Senaryo 8 ({label}): CreateDeviceViewModel geri dönmeli.");
    AssertTrue(
        returned!.CustomerId == model.CustomerId
        && returned.DeviceType == model.DeviceType
        && returned.Brand == model.Brand
        && returned.Model == model.Model
        && returned.SerialNumber == model.SerialNumber,
        $"Senaryo 8 ({label}): Girilen cihaz alanları korunmalı.");
    AssertTrue(
        returned.AvailableCustomers.Count > 0
        && returned.AvailableCustomers.All(c => c.Id != passiveCustId && c.Id != 999999),
        $"Senaryo 8 ({label}): AvailableCustomers aktif müşterilerle yeniden doldurulmalı ve pasif müşteriyi içermemeli.");

    var currentCount = await db.Devices.CountAsync();
    AssertTrue(currentCount == initialCount, $"Senaryo 8 ({label}): Veritabanı cihaz satır sayısı değişmemeli ({currentCount} != {initialCount}).");
}

Console.WriteLine("[PASS] Senaryo 8 — Olmayan (999999) ve pasif müşteriye cihaz bağlama engellendi, girilen veriler ve aktif müşteri listesi korundu (K3)");

// -----------------------------------------------------------------------------
// Senaryo 9: Hatalı Create ve Edit formlarının reddi (K4 & servis geçmişi transfer engeli)
// -----------------------------------------------------------------------------
var invalidCreateCases = new (string Label, CreateDeviceViewModel Model, string ExpectedField)[]
{
    (
        "boşluklu cihaz türü",
        new CreateDeviceViewModel
        {
            CustomerId = seedCustId,
            DeviceType = "   ",
            Brand = "Apple",
            Model = "Gun5Test BadType",
            SerialNumber = "SN-DAY5-BAD1"
        },
        nameof(CreateDeviceViewModel.DeviceType)
    ),
    (
        "boş marka",
        new CreateDeviceViewModel
        {
            CustomerId = seedCustId,
            DeviceType = "Akıllı Telefon",
            Brand = "",
            Model = "Gun5Test BadBrand",
            SerialNumber = "SN-DAY5-BAD2"
        },
        nameof(CreateDeviceViewModel.Brand)
    ),
    (
        "büyük/küçük harf duyarsız mükerrer seri numarası",
        new CreateDeviceViewModel
        {
            CustomerId = seedCustId,
            DeviceType = "Akıllı Telefon",
            Brand = "Apple",
            Model = "Gun5Test DupSerial",
            SerialNumber = "sn-ip14-2026-0001"
        },
        nameof(CreateDeviceViewModel.SerialNumber)
    )
};

foreach (var (label, model, expectedField) in invalidCreateCases)
{
    var controller = CreateController();
    ValidateIntoModelState(controller, model);
    var actionResult = await controller.Create(model);

    var viewResult = actionResult as ViewResult;
    AssertTrue(viewResult is not null, $"Senaryo 9 Create ({label}): ViewResult bekleniyordu.");
    AssertTrue(!controller.ModelState.IsValid, $"Senaryo 9 Create ({label}): ModelState geçersiz olmalı.");
    AssertTrue(
        controller.ModelState.ContainsKey(expectedField) && controller.ModelState[expectedField]!.Errors.Count > 0,
        $"Senaryo 9 Create ({label}): '{expectedField}' alanında doğrulama hatası bekleniyordu.");

    var returned = viewResult!.Model as CreateDeviceViewModel;
    AssertTrue(returned is not null, $"Senaryo 9 Create ({label}): CreateDeviceViewModel geri dönmeli.");
    AssertTrue(
        returned!.CustomerId == model.CustomerId
        && returned.DeviceType == model.DeviceType
        && returned.Brand == model.Brand
        && returned.Model == model.Model
        && returned.SerialNumber == model.SerialNumber,
        $"Senaryo 9 Create ({label}): Girilen alan değerleri korunmalı.");

    var currentCount = await db.Devices.CountAsync();
    AssertTrue(currentCount == initialCount, $"Senaryo 9 Create ({label}): Veritabanı satır sayısı değişmemeli.");
}

// Edit — Servis geçmişi olan seed cihazı başka müşteriye aktarma engeli
var origSeedDev = await db.Devices.AsNoTracking().FirstAsync(d => d.Id == seedDevId);
{
    var controller = CreateController();
    var transferModel = new EditDeviceViewModel
    {
        Id = seedDevId,
        CustomerId = seedCust2Id,
        DeviceType = origSeedDev.DeviceType,
        Brand = origSeedDev.Brand,
        Model = origSeedDev.Model,
        SerialNumber = origSeedDev.SerialNumber,
        IsActive = false
    };
    ValidateIntoModelState(controller, transferModel);
    var actionResult = await controller.Edit(seedDevId, transferModel);

    var viewResult = actionResult as ViewResult;
    AssertTrue(viewResult is not null, "Senaryo 9 Edit (servis geçmişi transfer): ViewResult bekleniyordu.");
    AssertTrue(!controller.ModelState.IsValid, "Senaryo 9 Edit (servis geçmişi transfer): ModelState geçersiz olmalı.");
    AssertTrue(
        controller.ModelState.ContainsKey(nameof(EditDeviceViewModel.CustomerId))
        && controller.ModelState[nameof(EditDeviceViewModel.CustomerId)]!.Errors
            .Any(e => e.ErrorMessage == "Servis geçmişi bulunan bir cihaz başka bir müşteriye aktarılamaz."),
        "Senaryo 9 Edit (servis geçmişi transfer): Beklenen CustomerId hata mesajı dönmeli.");

    var returned = viewResult!.Model as EditDeviceViewModel;
    AssertTrue(returned is not null && returned.HasServiceHistory && returned.IsActive == origSeedDev.IsActive,
        "Senaryo 9 Edit (servis geçmişi transfer): HasServiceHistory=true ve gerçek IsActive korunmalı.");

    var afterSeedDev = await db.Devices.AsNoTracking().FirstAsync(d => d.Id == seedDevId);
    AssertTrue(afterSeedDev.CustomerId == origSeedDev.CustomerId,
        "Senaryo 9 Edit (servis geçmişi transfer): Veritabanındaki CustomerId değişmemeli.");
}

// Edit — Servis geçmişi olmayan devId1 için pasif müşteriye aktarım ve mükerrer seri numarası engeli
var origDev1 = await db.Devices.AsNoTracking().FirstAsync(d => d.Id == devId1);
var invalidEditCases = new (string Label, EditDeviceViewModel Model, string ExpectedField)[]
{
    (
        "pasif müşteriye taşıma",
        new EditDeviceViewModel
        {
            Id = devId1,
            CustomerId = passiveCustId,
            DeviceType = "Tablet",
            Brand = "Samsung",
            Model = "Gun5Test PassiveMove",
            SerialNumber = "SN-DAY5-UPDATED",
            IsActive = false
        },
        nameof(EditDeviceViewModel.CustomerId)
    ),
    (
        "mükerrer seri numarası",
        new EditDeviceViewModel
        {
            Id = devId1,
            CustomerId = origDev1.CustomerId,
            DeviceType = "Tablet",
            Brand = "Samsung",
            Model = "Gun5Test DupEdit",
            SerialNumber = "SN-TP14-2026-0002",
            IsActive = false
        },
        nameof(EditDeviceViewModel.SerialNumber)
    )
};

foreach (var (label, model, expectedField) in invalidEditCases)
{
    var controller = CreateController();
    ValidateIntoModelState(controller, model);
    var actionResult = await controller.Edit(devId1, model);

    var viewResult = actionResult as ViewResult;
    AssertTrue(viewResult is not null, $"Senaryo 9 Edit ({label}): ViewResult bekleniyordu.");
    AssertTrue(!controller.ModelState.IsValid, $"Senaryo 9 Edit ({label}): ModelState geçersiz olmalı.");
    AssertTrue(
        controller.ModelState.ContainsKey(expectedField) && controller.ModelState[expectedField]!.Errors.Count > 0,
        $"Senaryo 9 Edit ({label}): '{expectedField}' alanında doğrulama hatası bekleniyordu.");

    var returned = viewResult!.Model as EditDeviceViewModel;
    AssertTrue(returned is not null, $"Senaryo 9 Edit ({label}): EditDeviceViewModel geri dönmeli.");
    AssertTrue(
        returned!.CustomerId == model.CustomerId
        && returned.DeviceType == model.DeviceType
        && returned.Brand == model.Brand
        && returned.Model == model.Model
        && returned.SerialNumber == model.SerialNumber,
        $"Senaryo 9 Edit ({label}): Girilen form değerleri korunmalı.");
    AssertTrue(returned.IsActive == origDev1.IsActive,
        $"Senaryo 9 Edit ({label}): DB'deki gerçek IsActive ({origDev1.IsActive}) korunmalı.");
    AssertTrue(returned.AvailableCustomers.Count > 0,
        $"Senaryo 9 Edit ({label}): AvailableCustomers yeniden doldurulmalı.");

    var afterDev1 = await db.Devices.AsNoTracking().FirstAsync(d => d.Id == devId1);
    AssertTrue(
        afterDev1.CustomerId == origDev1.CustomerId
        && afterDev1.DeviceType == origDev1.DeviceType
        && afterDev1.Brand == origDev1.Brand
        && afterDev1.Model == origDev1.Model
        && afterDev1.SerialNumber == origDev1.SerialNumber
        && afterDev1.IsActive == origDev1.IsActive,
        $"Senaryo 9 Edit ({label}): Veritabanındaki cihaz kaydı değişmemeli.");
}

Console.WriteLine("[PASS] Senaryo 9 — Hatalı Create (3/3 K4 vakası) ve Edit (servis geçmişi transferi + pasif müşteri + mükerrer seri no) formları reddedildi, veriler korundu");

// -----------------------------------------------------------------------------
// Senaryo 10: Index müşteri filtresi, arama, LIKE '%' kaçırma, durum filtresi ve sayfalama
// -----------------------------------------------------------------------------
var deactDev2 = await service.SetDeviceActiveStatusAsync(devId2, false);
AssertTrue(deactDev2.Succeeded, "Senaryo 10: devId2 pasifleştirilebilmeli.");

async Task<DeviceListViewModel> CallIndexAsync(
    int? customerId = null,
    string? q = null,
    bool? isActive = null,
    int page = 1,
    int pageSize = 10)
{
    var controller = CreateController();
    var res = await controller.Index(customerId, q, isActive, page, pageSize) as ViewResult;
    AssertTrue(res?.Model is DeviceListViewModel, "Index ViewResult + DeviceListViewModel dönmeli.");
    return (DeviceListViewModel)res!.Model!;
}

var byCustomer = await CallIndexAsync(customerId: seedCustId);
AssertTrue(byCustomer.CustomerIdFilter == seedCustId, "Senaryo 10: CustomerIdFilter korunmalı.");
AssertTrue(byCustomer.CustomerFilterName == "Ahmet Yılmaz", $"Senaryo 10: CustomerFilterName='Ahmet Yılmaz' bekleniyordu (gözlenen: '{byCustomer.CustomerFilterName}').");
AssertTrue(byCustomer.Items.Count >= 3 && byCustomer.Items.All(i => i.CustomerId == seedCustId),
    "Senaryo 10: customerId filtresi yalnızca seçili müşterinin cihazlarını dönmeli.");
AssertTrue(byCustomer.Items.Any(i => i.SerialNumber == "SN-IP14-2026-0001"), "Senaryo 10: customerId filtresi SN-IP14-2026-0001 içermeli.");
AssertTrue(byCustomer.Items.All(i => i.SerialNumber != "SN-TP14-2026-0002" && i.Id != devId1),
    "Senaryo 10: customerId filtresi diğer müşterilerin cihazlarını içermemeli.");

var bySearch = await CallIndexAsync(q: "ThinkPad");
AssertTrue(bySearch.Items.Any(i => i.SerialNumber == "SN-TP14-2026-0002"), "Senaryo 10: q='ThinkPad' SN-TP14-2026-0002 kaydını bulmalı.");
AssertTrue(bySearch.Items.All(i => i.SerialNumber != "SN-IP14-2026-0001"), "Senaryo 10: q='ThinkPad' SN-IP14-2026-0001 kaydını içermemeli.");

var wildcard = await CallIndexAsync(q: "100%");
AssertTrue(wildcard.Items.Count == 0 && wildcard.TotalCount == 0,
    $"Senaryo 10: q='100%' LIKE joker karakterini kaçırmalı (gözlenen: {wildcard.TotalCount}).");

var passiveOnly = await CallIndexAsync(isActive: false);
AssertTrue(passiveOnly.Items.Any(i => i.Id == devId2), "Senaryo 10: isActive=false pasif devId2 kaydını bulmalı.");
AssertTrue(passiveOnly.Items.All(i => i.SerialNumber != "SN-IP14-2026-0001"), "Senaryo 10: isActive=false aktif SN-IP14-2026-0001 kaydını içermemeli.");

var page1 = await CallIndexAsync(page: 1, pageSize: 2);
var page2 = await CallIndexAsync(page: 2, pageSize: 2);

AssertTrue(page1.TotalCount >= 6, $"Senaryo 10: Toplam cihaz sayısı >= 6 olmalı (gözlenen: {page1.TotalCount}).");
AssertTrue(page1.TotalPages == (int)Math.Ceiling(page1.TotalCount / 2.0), "Senaryo 10: TotalPages doğru hesaplanmalı.");
AssertTrue(page1.Items.Count == 2 && page2.Items.Count == 2, "Senaryo 10: Sayfa 1 ve 2'de ikişer kayıt olmalı.");
AssertTrue(!page1.HasPreviousPage && page1.HasNextPage, "Senaryo 10: Sayfa 1 HasPreviousPage=false, HasNextPage=true olmalı.");
AssertTrue(page2.HasPreviousPage && page2.HasNextPage, "Senaryo 10: Sayfa 2 HasPreviousPage=true, HasNextPage=true olmalı.");

var p1Ids = page1.Items.Select(i => i.Id).ToHashSet();
var p2Ids = page2.Items.Select(i => i.Id).ToHashSet();
AssertTrue(!p1Ids.Overlaps(p2Ids), "Senaryo 10: Sayfa 1 ve Sayfa 2 cihaz kimlikleri ayrık olmalı.");

var pageZero = await CallIndexAsync(page: 0, pageSize: 2);
AssertTrue(pageZero.CurrentPage == 1, $"Senaryo 10: page=0 CurrentPage=1 değerine sabitlenmeli (gözlenen: {pageZero.CurrentPage}).");

var pageOverflow = await CallIndexAsync(page: 99, pageSize: 2);
AssertTrue(pageOverflow.CurrentPage == pageOverflow.TotalPages,
    $"Senaryo 10: page=99 CurrentPage=TotalPages ({pageOverflow.TotalPages}) değerine sabitlenmeli (gözlenen: {pageOverflow.CurrentPage}).");
AssertTrue(!pageOverflow.HasNextPage, "Senaryo 10: Son sayfada HasNextPage=false olmalı.");

Console.WriteLine($"[PASS] Senaryo 10 — Index müşteri filtresi, arama ('ThinkPad'), LIKE '%' kaçırma, isActive=false ve sayfalama doğrulandı (TotalCount={page1.TotalCount}, TotalPages={page1.TotalPages}, page=0->1, page=99->{pageOverflow.CurrentPage})");

// -----------------------------------------------------------------------------
// Senaryo 11: Details servis geçmişi, Create(customerId) ön-seçimi ve Edit GET modeli
// -----------------------------------------------------------------------------
var detController = CreateController();
var detResult = await detController.Details(seedDevId) as ViewResult;
var detModel = detResult?.Model as DeviceDetailViewModel;
AssertTrue(detModel is not null, "Senaryo 11: Details ViewResult + DeviceDetailViewModel dönmeli.");
AssertTrue(detModel!.CustomerFullName == "Ahmet Yılmaz",
    $"Senaryo 11: CustomerFullName='Ahmet Yılmaz' bekleniyordu (gözlenen: '{detModel.CustomerFullName}').");
AssertTrue(detModel.TotalServiceOrderCount >= 1,
    $"Senaryo 11: TotalServiceOrderCount >= 1 olmalı (gözlenen: {detModel.TotalServiceOrderCount}).");
AssertTrue(
    detModel.ServiceOrders.Any(so => so.ServiceNumber == "SRV-000001" && so.StatusDisplayName == "Teslim Edildi"),
    "Senaryo 11: ServiceOrders içinde SRV-000001 ve Türkçe StatusDisplayName ('Teslim Edildi') bulunmalı.");

var createController = CreateController();
var createGetResult = await createController.Create(seedCustId) as ViewResult;
var createGetModel = createGetResult?.Model as CreateDeviceViewModel;
AssertTrue(createGetModel is not null, "Senaryo 11: Create(customerId) ViewResult + CreateDeviceViewModel dönmeli.");
AssertTrue(createGetModel!.CustomerId == seedCustId,
    $"Senaryo 11: Create(customerId) CustomerId={seedCustId} ön-seçili olmalı (gözlenen: {createGetModel.CustomerId}).");
AssertTrue(createGetModel.SelectedCustomerName == "Ahmet Yılmaz",
    $"Senaryo 11: SelectedCustomerName='Ahmet Yılmaz' bekleniyordu (gözlenen: '{createGetModel.SelectedCustomerName}').");
AssertTrue(createGetModel.AvailableCustomers.Any(c => c.Id == seedCustId),
    "Senaryo 11: AvailableCustomers ön-seçili müşteriyi içermeli.");

var editController = CreateController();
var editGetResult = await editController.Edit(seedDevId) as ViewResult;
var editGetModel = editGetResult?.Model as EditDeviceViewModel;
AssertTrue(editGetModel is not null && editGetModel.HasServiceHistory && editGetModel.IsActive,
    "Senaryo 11: Edit(seedDevId) GET modeli HasServiceHistory=true ve IsActive=true dönmeli.");

Console.WriteLine($"[PASS] Senaryo 11 — Details servis geçmişi (SRV-000001 / 'Teslim Edildi') ve Create(customerId={seedCustId}) ön-seçimi ('{createGetModel.SelectedCustomerName}') doğrulandı");

sealed class DummyTempDataProvider : ITempDataProvider
{
    private readonly Dictionary<string, object> _store = new();
    public IDictionary<string, object> LoadTempData(HttpContext context) => _store;
    public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
}

sealed class SimpleUrlHelper : IUrlHelper
{
    public ActionContext ActionContext { get; } = new();
    public string? Action(UrlActionContext actionContext) => null;
    public string? Content(string? contentPath) => contentPath;
    public bool IsLocalUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\");
    public string? Link(string? routeName, object? values) => null;
    public string? RouteUrl(UrlRouteContext routeContext) => null;
}
EOF

HARNESS_OUT="$TMP_DIR/harness.out"
if ! DAY5_TEST_CONN="$DB_CONN_STR" \
     DAY5_DEV_ID1="$DEV_ID1" \
     DAY5_DEV_ID2="$DEV_ID2" \
     DAY5_SEED_CUST_ID="$SEED_CUSTOMER_ID" \
     DAY5_SEED_CUST2_ID="$SEED_CUSTOMER2_ID" \
     DAY5_SEED_DEV_ID="$SEED_DEVICE_ID" \
     DAY5_PASSIVE_CUST_ID="$PASSIVE_CUST_ID" \
     dotnet run --project "$HARNESS_DIR/Day5Verifier.csproj" >"$HARNESS_OUT" 2>&1; then
    cat "$HARNESS_OUT" >&2
    fail "Bölüm B (Day5Verifier) çalıştırması başarısız oldu."
fi

while IFS= read -r line; do
    echo "$line"
    if [[ "$line" == "[PASS] "* ]]; then
        PASS_COUNT=$((PASS_COUNT + 1))
    fi
done < "$HARNESS_OUT"

assert_eq "$PASS_COUNT" "11" "Toplam 11 senaryonun tamamı PASS dönmeli"
echo "=== ÖZET: $PASS_COUNT/11 senaryo BAŞARILI, $FAIL_COUNT başarısız ==="
