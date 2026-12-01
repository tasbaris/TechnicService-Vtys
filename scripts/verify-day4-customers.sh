#!/usr/bin/env bash
set -euo pipefail

export PATH="/opt/homebrew/bin:/opt/homebrew/opt/postgresql@17/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin:/usr/local/share/dotnet:$HOME/.dotnet/tools:$PATH"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT_PATH="$REPO_ROOT/TechnicalService/TechnicalService.csproj"
BASE_URL="${DAY4_VERIFY_URL:-http://127.0.0.1:5086}"
DEV_PASS="${DAY4_DEV_PASS:-DevPass123!}"

TEST_PHONES_SQL="'05990000401','05990000402','05990000403','05990000404'"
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

reset_test_customers() {
    if [[ -n "${DB_PASSWORD:-}" ]]; then
        PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 -q -c "
            DELETE FROM \"Customers\" WHERE \"Phone\" IN ($TEST_PHONES_SQL);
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

    reset_test_customers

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

echo "=== Gün 4 Müşteri Yönetimi Backend Doğrulaması (Görünümsüz — Canlı HTTP + Controller/Service Entegrasyonu) ==="
load_db_config

# Pre-clean any leftover test customers and restore seed customer active status.
reset_test_customers

SEED_ID="$(run_psql_scalar "SELECT \"Id\" FROM \"Customers\" WHERE \"Phone\" = '05321000001';")"
if [[ -z "$SEED_ID" ]]; then
    fail "Seed müşteri (05321000001) veritabanında bulunamadı. Önce --seed çalıştırın."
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
s1_idx_code="$(http_get "$BASE_URL/Customers" "" "$TMP_DIR/s1_idx.hdr" "$TMP_DIR/s1_idx.body")"
s1_idx_loc="$(get_header "$TMP_DIR/s1_idx.hdr" "Location")"
assert_eq "$s1_idx_code" "302" "Senaryo 1: Oturumsuz GET /Customers HTTP 302 dönmeli"
assert_contains "$s1_idx_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET /Customers /Account/Login adresine yönlendirmeli"

s1_create_code="$(http_get "$BASE_URL/Customers/Create" "" "$TMP_DIR/s1_create.hdr" "$TMP_DIR/s1_create.body")"
s1_create_loc="$(get_header "$TMP_DIR/s1_create.hdr" "Location")"
assert_eq "$s1_create_code" "302" "Senaryo 1: Oturumsuz GET /Customers/Create HTTP 302 dönmeli"
assert_contains "$s1_create_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET /Customers/Create /Account/Login adresine yönlendirmeli"

s1_det_code="$(http_get "$BASE_URL/Customers/Details/1" "" "$TMP_DIR/s1_det.hdr" "$TMP_DIR/s1_det.body")"
s1_det_loc="$(get_header "$TMP_DIR/s1_det.hdr" "Location")"
assert_eq "$s1_det_code" "302" "Senaryo 1: Oturumsuz GET /Customers/Details/1 HTTP 302 dönmeli"
assert_contains "$s1_det_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET /Customers/Details/1 /Account/Login adresine yönlendirmeli"

pass "Senaryo 1 — Oturumsuz erişim koruması (GET /Customers, /Customers/Create, /Customers/Details/1 -> 302 /Account/Login)"

# ------------------------------------------------------------------------------
# Senaryo 2: Rol bazlı yetkilendirme — K9 (Technician reddi)
# ------------------------------------------------------------------------------
TECH_COOKIES="$TMP_DIR/tech.cookies"
s2_login_code="$(login_user "teknisyen@technicalservice.local" "$DEV_PASS" "$TECH_COOKIES" "$TMP_DIR/s2_login.hdr" "$TMP_DIR/s2_login.body")"
assert_eq "$s2_login_code" "302" "Senaryo 2: Technician girişi HTTP 302 dönmeli"

s2_get_code="$(http_get "$BASE_URL/Customers" "$TECH_COOKIES" "$TMP_DIR/s2_get.hdr" "$TMP_DIR/s2_get.body")"
s2_get_loc="$(get_header "$TMP_DIR/s2_get.hdr" "Location")"
assert_eq "$s2_get_code" "302" "Senaryo 2: Technician GET /Customers HTTP 302 dönmeli"
assert_contains "$s2_get_loc" "/Account/AccessDenied" "Senaryo 2: Technician GET /Customers /Account/AccessDenied adresine yönlendirmeli"

s2_get_denied="$(http_get "$(resolve_url "$s2_get_loc")" "$TECH_COOKIES" "$TMP_DIR/s2_get_denied.hdr" "$TMP_DIR/s2_get_denied.body")"
assert_eq "$s2_get_denied" "403" "Senaryo 2: Technician /Account/AccessDenied HTTP 403 dönmeli"

s2_tech_token="$(get_home_csrf_token "$TECH_COOKIES" "s2_tech")"
s2_post_code="$(curl -sS -D "$TMP_DIR/s2_post.hdr" -o "$TMP_DIR/s2_post.body" -w "%{http_code}" \
    -b "$TECH_COOKIES" -c "$TECH_COOKIES" \
    -X POST "$BASE_URL/Customers/Create" \
    --data-urlencode "FirstName=Yetkisiz" \
    --data-urlencode "LastName=Teknisyen" \
    --data-urlencode "Phone=05990000401" \
    --data-urlencode "Email=yetkisiz@example.com" \
    --data-urlencode "__RequestVerificationToken=$s2_tech_token")"
s2_post_loc="$(get_header "$TMP_DIR/s2_post.hdr" "Location")"
assert_eq "$s2_post_code" "302" "Senaryo 2: Technician POST /Customers/Create HTTP 302 dönmeli"
assert_contains "$s2_post_loc" "/Account/AccessDenied" "Senaryo 2: Technician POST /Customers/Create /Account/AccessDenied adresine yönlendirmeli"

s2_post_denied="$(http_get "$(resolve_url "$s2_post_loc")" "$TECH_COOKIES" "$TMP_DIR/s2_post_denied.hdr" "$TMP_DIR/s2_post_denied.body")"
assert_eq "$s2_post_denied" "403" "Senaryo 2: Technician POST sonrası /Account/AccessDenied HTTP 403 dönmeli"

pass "Senaryo 2 — Rol bazlı yetkilendirme K9 (Technician GET /Customers -> 302 -> 403, geçerli CSRF ile POST /Customers/Create -> 302 -> 403)"

# ------------------------------------------------------------------------------
# Senaryo 3: Antiforgery zorunluluğu (Advisor tokensiz POST -> 400)
# ------------------------------------------------------------------------------
ADVISOR_COOKIES="$TMP_DIR/advisor.cookies"
s3_login_code="$(login_user "danisman@technicalservice.local" "$DEV_PASS" "$ADVISOR_COOKIES" "$TMP_DIR/s3_login.hdr" "$TMP_DIR/s3_login.body")"
assert_eq "$s3_login_code" "302" "Senaryo 3: Advisor girişi HTTP 302 dönmeli"

s3_create_code="$(curl -sS -D "$TMP_DIR/s3_create.hdr" -o "$TMP_DIR/s3_create.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Create" \
    --data-urlencode "FirstName=NoToken" \
    --data-urlencode "LastName=Test" \
    --data-urlencode "Phone=05990000401")"
assert_eq "$s3_create_code" "400" "Senaryo 3: Tokensiz POST /Customers/Create HTTP 400 dönmeli"

s3_edit_code="$(curl -sS -D "$TMP_DIR/s3_edit.hdr" -o "$TMP_DIR/s3_edit.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Edit/1" \
    --data-urlencode "Id=1" \
    --data-urlencode "FirstName=NoToken" \
    --data-urlencode "LastName=Test" \
    --data-urlencode "Phone=05990000401")"
assert_eq "$s3_edit_code" "400" "Senaryo 3: Tokensiz POST /Customers/Edit/1 HTTP 400 dönmeli"

s3_deact_code="$(curl -sS -D "$TMP_DIR/s3_deact.hdr" -o "$TMP_DIR/s3_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Deactivate/1")"
assert_eq "$s3_deact_code" "400" "Senaryo 3: Tokensiz POST /Customers/Deactivate/1 HTTP 400 dönmeli"

s3_act_code="$(curl -sS -D "$TMP_DIR/s3_act.hdr" -o "$TMP_DIR/s3_act.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Activate/1")"
assert_eq "$s3_act_code" "400" "Senaryo 3: Tokensiz POST /Customers/Activate/1 HTTP 400 dönmeli"

pass "Senaryo 3 — Antiforgery zorunluluğu (Advisor tokensiz POST Create/Edit/Deactivate/Activate -> tümü HTTP 400)"

# ------------------------------------------------------------------------------
# Senaryo 4: Canlı HTTP ile geçerli müşteri oluşturma (e-postalı + boş e-postalı)
# ------------------------------------------------------------------------------
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s4_create1")"
s4_c1_code="$(curl -sS -D "$TMP_DIR/s4_c1.hdr" -o "$TMP_DIR/s4_c1.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Create" \
    --data-urlencode "FirstName=Deniz" \
    --data-urlencode "LastName=Aydın" \
    --data-urlencode "Phone=0599 000 04 01" \
    --data-urlencode "Email=Gun4.Test1@Example.com" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s4_c1_loc="$(get_header "$TMP_DIR/s4_c1.hdr" "Location")"
assert_eq "$s4_c1_code" "302" "Senaryo 4: Geçerli POST /Customers/Create (1. müşteri) HTTP 302 dönmeli"
assert_contains "$s4_c1_loc" "/Customers/Details/" "Senaryo 4: 1. müşteri oluşturma /Customers/Details/{id} adresine yönlendirmeli"

ID1="${s4_c1_loc##*/}"
s4_c1_db="$(run_psql_scalar "SELECT \"Phone\" || '|' || COALESCE(\"Email\", '<NULL>') || '|' || CASE WHEN \"IsActive\" THEN 't' ELSE 'f' END FROM \"Customers\" WHERE \"Id\" = $ID1;")"
assert_eq "$s4_c1_db" "05990000401|gun4.test1@example.com|t" "Senaryo 4: 1. müşteri PostgreSQL normalizasyonu doğrulanmalı"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s4_create2")"
s4_c2_code="$(curl -sS -D "$TMP_DIR/s4_c2.hdr" -o "$TMP_DIR/s4_c2.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Create" \
    --data-urlencode "FirstName=Ece" \
    --data-urlencode "LastName=Demir" \
    --data-urlencode "Phone=05990000402" \
    --data-urlencode "Email=" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s4_c2_loc="$(get_header "$TMP_DIR/s4_c2.hdr" "Location")"
assert_eq "$s4_c2_code" "302" "Senaryo 4: Boş e-postalı 2. müşteri POST /Customers/Create HTTP 302 dönmeli"
ID2="${s4_c2_loc##*/}"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s4_create3")"
s4_c3_code="$(curl -sS -D "$TMP_DIR/s4_c3.hdr" -o "$TMP_DIR/s4_c3.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Create" \
    --data-urlencode "FirstName=Kaan" \
    --data-urlencode "LastName=Çelik" \
    --data-urlencode "Phone=05990000403" \
    --data-urlencode "Email=   " \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s4_c3_loc="$(get_header "$TMP_DIR/s4_c3.hdr" "Location")"
assert_eq "$s4_c3_code" "302" "Senaryo 4: Yalnızca boşluk e-postalı 3. müşteri POST /Customers/Create HTTP 302 dönmeli"
ID3="${s4_c3_loc##*/}"

s4_null_emails="$(run_psql_scalar "SELECT COUNT(*) FROM \"Customers\" WHERE \"Id\" IN ($ID2, $ID3) AND \"Email\" IS NULL;")"
assert_eq "$s4_null_emails" "2" "Senaryo 4: Boş/boşluklu e-postalı iki müşteri de PostgreSQL'de Email IS NULL olmalı (IX_Customers_Email çakışmasız)"

pass "Senaryo 4 — Canlı HTTP geçerli müşteri oluşturma (id=$ID1 normalize telefon/e-posta, id=$ID2 & id=$ID3 Email IS NULL çakışmasız)"

# ------------------------------------------------------------------------------
# Senaryo 5: Canlı HTTP geçerli müşteri düzenleme + 400/404 kontrolleri
# ------------------------------------------------------------------------------
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s5_edit")"
s5_edit_code="$(curl -sS -D "$TMP_DIR/s5_edit.hdr" -o "$TMP_DIR/s5_edit.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Edit/$ID1" \
    --data-urlencode "Id=$ID1" \
    --data-urlencode "FirstName=Deniz" \
    --data-urlencode "LastName=GüncelAydın" \
    --data-urlencode "Phone=0599 000 04 04" \
    --data-urlencode "Email=Gun4.Updated@Example.com" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s5_edit_loc="$(get_header "$TMP_DIR/s5_edit.hdr" "Location")"
assert_eq "$s5_edit_code" "302" "Senaryo 5: Geçerli POST /Customers/Edit/$ID1 HTTP 302 dönmeli"
assert_eq "$s5_edit_loc" "/Customers/Details/$ID1" "Senaryo 5: Edit sonrası /Customers/Details/$ID1 yönlendirmesi beklenir"

s5_edit_db="$(run_psql_scalar "SELECT \"LastName\" || '|' || \"Phone\" || '|' || COALESCE(\"Email\", '<NULL>') || '|' || CASE WHEN \"IsActive\" THEN 't' ELSE 'f' END FROM \"Customers\" WHERE \"Id\" = $ID1;")"
assert_eq "$s5_edit_db" "GüncelAydın|05990000404|gun4.updated@example.com|t" "Senaryo 5: Edit sonrası PostgreSQL alanları güncellenmiş olmalı"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s5_mismatch")"
s5_mismatch_code="$(curl -sS -D "$TMP_DIR/s5_mismatch.hdr" -o "$TMP_DIR/s5_mismatch.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Edit/$ID1" \
    --data-urlencode "Id=999999" \
    --data-urlencode "FirstName=Deniz" \
    --data-urlencode "LastName=GüncelAydın" \
    --data-urlencode "Phone=05990000404" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s5_mismatch_code" "400" "Senaryo 5: Rota/model Id uyuşmazlığı HTTP 400 dönmeli"

s5_404_det="$(http_get "$BASE_URL/Customers/Details/999999" "$ADVISOR_COOKIES" "$TMP_DIR/s5_404_det.hdr" "$TMP_DIR/s5_404_det.body")"
assert_eq "$s5_404_det" "404" "Senaryo 5: GET /Customers/Details/999999 HTTP 404 dönmeli"

s5_404_edit_get="$(http_get "$BASE_URL/Customers/Edit/999999" "$ADVISOR_COOKIES" "$TMP_DIR/s5_404_edit_get.hdr" "$TMP_DIR/s5_404_edit_get.body")"
assert_eq "$s5_404_edit_get" "404" "Senaryo 5: GET /Customers/Edit/999999 HTTP 404 dönmeli"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s5_404_post")"
s5_404_edit_post="$(curl -sS -D "$TMP_DIR/s5_404_edit_post.hdr" -o "$TMP_DIR/s5_404_edit_post.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Edit/999999" \
    --data-urlencode "Id=999999" \
    --data-urlencode "FirstName=Olmayan" \
    --data-urlencode "LastName=Müşteri" \
    --data-urlencode "Phone=05990000499" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s5_404_edit_post" "404" "Senaryo 5: POST /Customers/Edit/999999 HTTP 404 dönmeli"

s5_404_deact="$(curl -sS -D "$TMP_DIR/s5_404_deact.hdr" -o "$TMP_DIR/s5_404_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Deactivate/999999" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s5_404_deact" "404" "Senaryo 5: POST /Customers/Deactivate/999999 HTTP 404 dönmeli"

pass "Senaryo 5 — Canlı HTTP geçerli düzenleme + 400/404 kontrolleri (Edit id=$ID1 -> 302, Id uyuşmazlığı -> 400, Details/Edit/Deactivate 999999 -> 404)"

# ------------------------------------------------------------------------------
# Senaryo 6: Pasifleştirme, aktifleştirme, returnUrl güvenliği ve K3 silme kuralı
# ------------------------------------------------------------------------------
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_deact")"
s6_deact_code="$(curl -sS -D "$TMP_DIR/s6_deact.hdr" -o "$TMP_DIR/s6_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Deactivate/$ID1" \
    --data-urlencode "returnUrl=/Customers?isActive=false" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s6_deact_loc="$(get_header "$TMP_DIR/s6_deact.hdr" "Location")"
assert_eq "$s6_deact_code" "302" "Senaryo 6: POST /Customers/Deactivate/$ID1 HTTP 302 dönmeli"
assert_eq "$s6_deact_loc" "/Customers?isActive=false" "Senaryo 6: Yerel returnUrl korunmalı"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Customers\" WHERE \"Id\" = $ID1;")" "f" "Senaryo 6: id=$ID1 PostgreSQL'de IsActive=f olmalı"

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_act")"
s6_act_code="$(curl -sS -D "$TMP_DIR/s6_act.hdr" -o "$TMP_DIR/s6_act.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Activate/$ID1" \
    --data-urlencode "returnUrl=https://evil.example" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
s6_act_loc="$(get_header "$TMP_DIR/s6_act.hdr" "Location")"
assert_eq "$s6_act_code" "302" "Senaryo 6: POST /Customers/Activate/$ID1 HTTP 302 dönmeli"
assert_eq "$s6_act_loc" "/Customers/Details/$ID1" "Senaryo 6: Dış returnUrl (open redirect) reddedilip /Customers/Details/$ID1 adresine dönülmeli"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Customers\" WHERE \"Id\" = $ID1;")" "t" "Senaryo 6: id=$ID1 PostgreSQL'de IsActive=t olmalı"

# K3: Seed müşteri (bağlı cihaz ve servis kaydı olan) pasifleştirilebilir, bağlı cihazları korunur
adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_seed_deact")"
s6_seed_deact_code="$(curl -sS -D "$TMP_DIR/s6_seed_deact.hdr" -o "$TMP_DIR/s6_seed_deact.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Deactivate/$SEED_ID" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s6_seed_deact_code" "302" "Senaryo 6: Seed müşteri pasifleştirme HTTP 302 dönmeli"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Customers\" WHERE \"Id\" = $SEED_ID;")" "f" "Senaryo 6: Seed müşteri pasifleştirme sonrası IsActive=f olmalı"

s6_seed_devices="$(run_psql_scalar "SELECT COUNT(*) FROM \"Devices\" WHERE \"CustomerId\" = $SEED_ID;")"
if [[ "$s6_seed_devices" -lt 1 ]]; then
    fail "Senaryo 6: Seed müşteri pasifleştirildikten sonra bağlı cihaz sayısı >= 1 olmalı (gözlenen: $s6_seed_devices)"
fi

adv_token="$(get_home_csrf_token "$ADVISOR_COOKIES" "s6_seed_act")"
s6_seed_act_code="$(curl -sS -D "$TMP_DIR/s6_seed_act.hdr" -o "$TMP_DIR/s6_seed_act.body" -w "%{http_code}" \
    -b "$ADVISOR_COOKIES" -c "$ADVISOR_COOKIES" \
    -X POST "$BASE_URL/Customers/Activate/$SEED_ID" \
    --data-urlencode "__RequestVerificationToken=$adv_token")"
assert_eq "$s6_seed_act_code" "302" "Senaryo 6: Seed müşteri aktifleştirme HTTP 302 dönmeli"
assert_eq "$(run_psql_scalar "SELECT \"IsActive\" FROM \"Customers\" WHERE \"Id\" = $SEED_ID;")" "t" "Senaryo 6: Seed müşteri aktifleştirme sonrası IsActive=t olmalı"

pass "Senaryo 6 — Pasifleştirme/aktifleştirme, returnUrl open-redirect koruması ve K3 silme kuralı (seed id=$SEED_ID pasif->aktif, bağlı cihaz=$s6_seed_devices)"

# ------------------------------------------------------------------------------
# Bölüm B: Doğrudan Controller + ViewModel + Service + PostgreSQL Entegrasyon Testi
# ------------------------------------------------------------------------------
echo "--- Bölüm B: Doğrudan Controller + ViewModel + Service + PostgreSQL Entegrasyonu ---"

HARNESS_DIR="$TMP_DIR/Day4Verifier"
mkdir -p "$HARNESS_DIR"

cat > "$HARNESS_DIR/Day4Verifier.csproj" <<EOF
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
using TechnicalService.Services.Customers;
using TechnicalService.ViewModels.Customers;

var connStr = Environment.GetEnvironmentVariable("DAY4_TEST_CONN")
    ?? throw new InvalidOperationException("DAY4_TEST_CONN eksik.");
var id1 = int.Parse(Environment.GetEnvironmentVariable("DAY4_ID1")
    ?? throw new InvalidOperationException("DAY4_ID1 eksik."));
var id2 = int.Parse(Environment.GetEnvironmentVariable("DAY4_ID2")
    ?? throw new InvalidOperationException("DAY4_ID2 eksik."));
var seedId = int.Parse(Environment.GetEnvironmentVariable("DAY4_SEED_ID")
    ?? throw new InvalidOperationException("DAY4_SEED_ID eksik."));

var options = new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseNpgsql(connStr)
    .Options;

await using var db = new ApplicationDbContext(options);
var service = new CustomerService(db);

CustomersController CreateController()
{
    var httpContext = new DefaultHttpContext();
    var controller = new CustomersController(service)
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
// Senaryo 7: Hatalı Create formlarının reddi ve girilen değerlerin korunması (K4)
// -----------------------------------------------------------------------------
var initialCount = await db.Customers.CountAsync();
var invalidCreateCases = new (string Label, CreateCustomerViewModel Model, string ExpectedField)[]
{
    (
        "boşluklu ad",
        new CreateCustomerViewModel { FirstName = "   ", LastName = "Test", Phone = "05990000499", Email = "valid@example.com" },
        nameof(CreateCustomerViewModel.FirstName)
    ),
    (
        "harfli telefon",
        new CreateCustomerViewModel { FirstName = "Ali", LastName = "Veli", Phone = "abc123", Email = "valid@example.com" },
        nameof(CreateCustomerViewModel.Phone)
    ),
    (
        "kısa telefon",
        new CreateCustomerViewModel { FirstName = "Ali", LastName = "Veli", Phone = "0532123", Email = "valid@example.com" },
        nameof(CreateCustomerViewModel.Phone)
    ),
    (
        "geçersiz e-posta",
        new CreateCustomerViewModel { FirstName = "Ali", LastName = "Veli", Phone = "05990000499", Email = "gecersiz-eposta" },
        nameof(CreateCustomerViewModel.Email)
    ),
    (
        "mükerrer telefon",
        new CreateCustomerViewModel { FirstName = "Ali", LastName = "Veli", Phone = "0532 100 00 01", Email = "benzersiz401@example.com" },
        nameof(CreateCustomerViewModel.Phone)
    ),
    (
        "büyük harfli mükerrer e-posta",
        new CreateCustomerViewModel { FirstName = "Ali", LastName = "Veli", Phone = "05990000498", Email = "AHMET.YILMAZ@EXAMPLE.COM" },
        nameof(CreateCustomerViewModel.Email)
    )
};

foreach (var (label, model, expectedField) in invalidCreateCases)
{
    var controller = CreateController();
    ValidateIntoModelState(controller, model);
    var actionResult = await controller.Create(model);

    var viewResult = actionResult as ViewResult;
    AssertTrue(viewResult is not null, $"Senaryo 7 ({label}): ViewResult bekleniyordu.");
    AssertTrue(!controller.ModelState.IsValid, $"Senaryo 7 ({label}): ModelState geçersiz olmalı.");
    AssertTrue(
        controller.ModelState.ContainsKey(expectedField) && controller.ModelState[expectedField]!.Errors.Count > 0,
        $"Senaryo 7 ({label}): '{expectedField}' alanında doğrulama hatası bekleniyordu.");

    var returned = viewResult!.Model as CreateCustomerViewModel;
    AssertTrue(returned is not null, $"Senaryo 7 ({label}): CreateCustomerViewModel geri dönmeli.");
    AssertTrue(
        returned!.FirstName == model.FirstName
        && returned.LastName == model.LastName
        && returned.Phone == model.Phone
        && returned.Email == model.Email,
        $"Senaryo 7 ({label}): Kullanıcı tarafından girilen alan değerleri korunmalı.");

    var currentCount = await db.Customers.CountAsync();
    AssertTrue(currentCount == initialCount, $"Senaryo 7 ({label}): Veritabanı satır sayısı değişmemeli ({currentCount} != {initialCount}).");
}

Console.WriteLine("[PASS] Senaryo 7 — Hatalı Create formları reddedildi ve girilen değerler korundu (6/6 K4 vakası, DB satır sayısı sabit)");

// -----------------------------------------------------------------------------
// Senaryo 8: Hatalı Edit formlarının reddi, değerlerin ve IsActive bilgisinin korunması
// -----------------------------------------------------------------------------
var origId1 = await db.Customers.AsNoTracking().FirstAsync(c => c.Id == id1);

var invalidEditCases = new (string Label, EditCustomerViewModel Model, string ExpectedField)[]
{
    (
        "mükerrer telefon",
        new EditCustomerViewModel
        {
            Id = id1,
            FirstName = "DenizYeni",
            LastName = "AydınYeni",
            Phone = "05321000001",
            Email = "gun4.updated@example.com",
            IsActive = false
        },
        nameof(EditCustomerViewModel.Phone)
    ),
    (
        "büyük harfli mükerrer e-posta",
        new EditCustomerViewModel
        {
            Id = id1,
            FirstName = "DenizYeni",
            LastName = "AydınYeni",
            Phone = "05990000404",
            Email = "AHMET.YILMAZ@EXAMPLE.COM",
            IsActive = false
        },
        nameof(EditCustomerViewModel.Email)
    )
};

foreach (var (label, model, expectedField) in invalidEditCases)
{
    var controller = CreateController();
    ValidateIntoModelState(controller, model);
    var actionResult = await controller.Edit(id1, model);

    var viewResult = actionResult as ViewResult;
    AssertTrue(viewResult is not null, $"Senaryo 8 ({label}): ViewResult bekleniyordu.");
    AssertTrue(!controller.ModelState.IsValid, $"Senaryo 8 ({label}): ModelState geçersiz olmalı.");
    AssertTrue(
        controller.ModelState.ContainsKey(expectedField) && controller.ModelState[expectedField]!.Errors.Count > 0,
        $"Senaryo 8 ({label}): '{expectedField}' alanında doğrulama hatası bekleniyordu.");

    var returned = viewResult!.Model as EditCustomerViewModel;
    AssertTrue(returned is not null, $"Senaryo 8 ({label}): EditCustomerViewModel geri dönmeli.");
    AssertTrue(
        returned!.FirstName == model.FirstName
        && returned.LastName == model.LastName
        && returned.Phone == model.Phone
        && returned.Email == model.Email,
        $"Senaryo 8 ({label}): Girilen form değerleri korunmalı.");
    AssertTrue(returned.IsActive == origId1.IsActive, $"Senaryo 8 ({label}): DB'deki gerçek IsActive değeri ({origId1.IsActive}) korunmalı.");

    var afterId1 = await db.Customers.AsNoTracking().FirstAsync(c => c.Id == id1);
    AssertTrue(
        afterId1.FirstName == origId1.FirstName
        && afterId1.LastName == origId1.LastName
        && afterId1.Phone == origId1.Phone
        && afterId1.Email == origId1.Email
        && afterId1.IsActive == origId1.IsActive,
        $"Senaryo 8 ({label}): Veritabanındaki müşteri kaydı değişmemeli.");
}

Console.WriteLine("[PASS] Senaryo 8 — Hatalı Edit formları reddedildi, kullanıcı girişi + gerçek IsActive korundu ve DB satırı değişmedi");

// -----------------------------------------------------------------------------
// Senaryo 9: Index arama, durum filtresi ve LIKE joker karakter kaçırma
// -----------------------------------------------------------------------------
var deactId2 = await service.SetCustomerActiveStatusAsync(id2, false);
AssertTrue(deactId2.Succeeded, "Senaryo 9: id2 pasifleştirilebilmeli.");

async Task<CustomerListViewModel> CallIndexAsync(string? q = null, bool? isActive = null, int page = 1, int pageSize = 10)
{
    var controller = CreateController();
    var res = await controller.Index(q, isActive, page, pageSize) as ViewResult;
    AssertTrue(res?.Model is CustomerListViewModel, "Index ViewResult + CustomerListViewModel dönmeli.");
    return (CustomerListViewModel)res!.Model!;
}

var byName = await CallIndexAsync(q: "Ahmet Yılmaz");
AssertTrue(byName.Items.Any(i => i.Phone == "05321000001"), "Senaryo 9: q='Ahmet Yılmaz' 05321000001 kaydını bulmalı.");
AssertTrue(byName.Items.All(i => i.Phone != "05331000002"), "Senaryo 9: q='Ahmet Yılmaz' 05331000002 kaydını içermemeli.");

var byPhone = await CallIndexAsync(q: "0533 100");
AssertTrue(byPhone.Items.Any(i => i.Phone == "05331000002"), "Senaryo 9: q='0533 100' 05331000002 kaydını bulmalı.");
AssertTrue(byPhone.Items.All(i => i.Phone != "05321000001"), "Senaryo 9: q='0533 100' 05321000001 kaydını içermemeli.");

var byEmail = await CallIndexAsync(q: "zeynep.kaya@example.com");
AssertTrue(byEmail.Items.Any(i => i.Phone == "05331000002"), "Senaryo 9: q='zeynep.kaya@example.com' 05331000002 kaydını bulmalı.");

var passiveOnly = await CallIndexAsync(isActive: false);
AssertTrue(passiveOnly.Items.Any(i => i.Phone == "05990000402"), "Senaryo 9: isActive=false pasif 05990000402 kaydını bulmalı.");
AssertTrue(passiveOnly.Items.All(i => i.Phone != "05321000001"), "Senaryo 9: isActive=false aktif 05321000001 kaydını içermemeli.");

var wildcard = await CallIndexAsync(q: "100%");
AssertTrue(wildcard.Items.Count == 0 && wildcard.TotalCount == 0, $"Senaryo 9: q='100%' LIKE joker karakterini kaçırmalı (gözlenen: {wildcard.TotalCount}).");

var notFoundSearch = await CallIndexAsync(q: "olmayan_musteri_xyz_999");
AssertTrue(notFoundSearch.Items.Count == 0 && notFoundSearch.TotalCount == 0, "Senaryo 9: Olmayan arama 0 kayıt dönmeli.");

Console.WriteLine("[PASS] Senaryo 9 — Index arama (ad/telefon/e-posta), isActive=false filtresi, LIKE '%' kaçırma ve boş sonuç doğrulandı");

// -----------------------------------------------------------------------------
// Senaryo 10: Index sayfalama ve sınır değerler
// -----------------------------------------------------------------------------
var page1 = await CallIndexAsync(page: 1, pageSize: 2);
var page2 = await CallIndexAsync(page: 2, pageSize: 2);

AssertTrue(page1.TotalCount >= 6, $"Senaryo 10: Toplam müşteri sayısı >= 6 olmalı (gözlenen: {page1.TotalCount}).");
AssertTrue(page1.TotalPages == (int)Math.Ceiling(page1.TotalCount / 2.0), "Senaryo 10: TotalPages doğru hesaplanmalı.");
AssertTrue(page1.Items.Count == 2 && page2.Items.Count == 2, "Senaryo 10: Sayfa 1 ve 2'de ikişer kayıt olmalı.");
AssertTrue(!page1.HasPreviousPage && page1.HasNextPage, "Senaryo 10: Sayfa 1 HasPreviousPage=false, HasNextPage=true olmalı.");
AssertTrue(page2.HasPreviousPage && page2.HasNextPage, "Senaryo 10: Sayfa 2 HasPreviousPage=true, HasNextPage=true olmalı.");

var p1Ids = page1.Items.Select(i => i.Id).ToHashSet();
var p2Ids = page2.Items.Select(i => i.Id).ToHashSet();
AssertTrue(!p1Ids.Overlaps(p2Ids), "Senaryo 10: Sayfa 1 ve Sayfa 2 müşteri kimlikleri ayrık olmalı.");

var pageZero = await CallIndexAsync(page: 0, pageSize: 2);
AssertTrue(pageZero.CurrentPage == 1, $"Senaryo 10: page=0 CurrentPage=1 değerine sabitlenmeli (gözlenen: {pageZero.CurrentPage}).");

var pageOverflow = await CallIndexAsync(page: 99, pageSize: 2);
AssertTrue(pageOverflow.CurrentPage == pageOverflow.TotalPages, $"Senaryo 10: page=99 CurrentPage=TotalPages ({pageOverflow.TotalPages}) değerine sabitlenmeli (gözlenen: {pageOverflow.CurrentPage}).");
AssertTrue(!pageOverflow.HasNextPage, "Senaryo 10: Son sayfada HasNextPage=false olmalı.");

Console.WriteLine($"[PASS] Senaryo 10 — Index sayfalama ve sınır değerler doğrulandı (TotalCount={page1.TotalCount}, TotalPages={page1.TotalPages}, page=0->1, page=99->{pageOverflow.CurrentPage})");

// -----------------------------------------------------------------------------
// Senaryo 11: Details ve Edit GET modelleri
// -----------------------------------------------------------------------------
var detController = CreateController();
var detResult = await detController.Details(seedId) as ViewResult;
var detModel = detResult?.Model as CustomerDetailViewModel;
AssertTrue(detModel is not null, "Senaryo 11: Details ViewResult + CustomerDetailViewModel dönmeli.");
AssertTrue(detModel!.FullName == "Ahmet Yılmaz", $"Senaryo 11: FullName='Ahmet Yılmaz' bekleniyordu (gözlenen: '{detModel.FullName}').");
AssertTrue(detModel.Devices.Any(d => d.Model == "iPhone 14"), "Senaryo 11: Bağlı cihazlarda 'iPhone 14' bulunmalı.");
AssertTrue(detModel.TotalServiceOrderCount >= 1, $"Senaryo 11: TotalServiceOrderCount >= 1 olmalı (gözlenen: {detModel.TotalServiceOrderCount}).");

var editController = CreateController();
var editResult = await editController.Edit(seedId) as ViewResult;
var editModel = editResult?.Model as EditCustomerViewModel;
AssertTrue(editModel is not null, "Senaryo 11: Edit GET ViewResult + EditCustomerViewModel dönmeli.");
AssertTrue(
    editModel!.Id == seedId
    && editModel.FirstName == "Ahmet"
    && editModel.LastName == "Yılmaz"
    && editModel.Phone == "05321000001"
    && editModel.Email == "ahmet.yilmaz@example.com"
    && editModel.IsActive,
    "Senaryo 11: Edit GET modeli veritabanı değerleriyle birebir eşleşmeli.");

Console.WriteLine($"[PASS] Senaryo 11 — Details ve Edit GET modelleri doğrulandı (seed id={seedId}: '{detModel.FullName}', iPhone 14, TotalServiceOrderCount={detModel.TotalServiceOrderCount})");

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
if ! DAY4_TEST_CONN="$DB_CONN_STR" DAY4_ID1="$ID1" DAY4_ID2="$ID2" DAY4_SEED_ID="$SEED_ID" \
    dotnet run --project "$HARNESS_DIR/Day4Verifier.csproj" >"$HARNESS_OUT" 2>&1; then
    cat "$HARNESS_OUT" >&2
    fail "Bölüm B (Day4Verifier) çalıştırması başarısız oldu."
fi

while IFS= read -r line; do
    echo "$line"
    if [[ "$line" == "[PASS] "* ]]; then
        PASS_COUNT=$((PASS_COUNT + 1))
    fi
done < "$HARNESS_OUT"

assert_eq "$PASS_COUNT" "11" "Toplam 11 senaryonun tamamı PASS dönmeli"
echo "=== ÖZET: $PASS_COUNT/11 senaryo BAŞARILI, $FAIL_COUNT başarısız ==="
