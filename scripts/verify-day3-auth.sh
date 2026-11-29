#!/usr/bin/env bash
set -euo pipefail

export PATH="/opt/homebrew/bin:/opt/homebrew/opt/postgresql@17/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin:/usr/local/share/dotnet:$HOME/.dotnet/tools:$PATH"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT_PATH="$REPO_ROOT/TechnicalService/TechnicalService.csproj"
BASE_URL="${DAY3_VERIFY_URL:-http://127.0.0.1:5085}"
TEST_EMAIL="gun3.test@technicalservice.local"
TEST_PASS="TestUser123!"
DEV_PASS="${DAY3_DEV_PASS:-DevPass123!}"

TMP_DIR="$(mktemp -d)"
SERVER_PID=""
PASS_COUNT=0
FAIL_COUNT=0

# Parse DB connection settings silently from .NET User Secrets without echoing secrets.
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

    if [[ -n "${DB_PASSWORD:-}" ]]; then
        PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 -q -c "
            DELETE FROM \"AspNetUserRoles\"
            WHERE \"UserId\" IN (SELECT \"Id\" FROM \"AspNetUsers\" WHERE \"Email\" = '$TEST_EMAIL');
            DELETE FROM \"AspNetUsers\"
            WHERE \"Email\" = '$TEST_EMAIL';
        " >/dev/null 2>&1 || true
    fi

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

resolve_url() {
    local location="$1"
    if [[ "$location" == http://* || "$location" == https://* ]]; then
        printf '%s' "$location"
    else
        printf '%s%s' "$BASE_URL" "$location"
    fi
}

echo "=== Gün 3 Kimlik Doğrulama, Yetkilendirme, Antiforgery ve Pasif Kullanıcı Doğrulaması ==="
load_db_config

# Pre-clean any leftover temporary test user before starting.
PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 -q -c "
    DELETE FROM \"AspNetUserRoles\"
    WHERE \"UserId\" IN (SELECT \"Id\" FROM \"AspNetUsers\" WHERE \"Email\" = '$TEST_EMAIL');
    DELETE FROM \"AspNetUsers\"
    WHERE \"Email\" = '$TEST_EMAIL';
"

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

# ------------------------------------------------------------------------------
# Senaryo 1: Oturumsuz erişim koruması
# ------------------------------------------------------------------------------
s1_home_code="$(http_get "$BASE_URL/" "" "$TMP_DIR/s1_home.hdr" "$TMP_DIR/s1_home.body")"
s1_home_loc="$(get_header "$TMP_DIR/s1_home.hdr" "Location")"
assert_eq "$s1_home_code" "302" "Senaryo 1: Oturumsuz GET / HTTP 302 dönmeli"
assert_contains "$s1_home_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET / Location /Account/Login içermeli"

s1_users_code="$(http_get "$BASE_URL/Users" "" "$TMP_DIR/s1_users.hdr" "$TMP_DIR/s1_users.body")"
s1_users_loc="$(get_header "$TMP_DIR/s1_users.hdr" "Location")"
assert_eq "$s1_users_code" "302" "Senaryo 1: Oturumsuz GET /Users HTTP 302 dönmeli"
assert_contains "$s1_users_loc" "/Account/Login" "Senaryo 1: Oturumsuz GET /Users Location /Account/Login içermeli"
pass "Senaryo 1 — Oturumsuz erişim koruması (GET / -> 302 $s1_home_loc, GET /Users -> 302 $s1_users_loc)"

# ------------------------------------------------------------------------------
# Senaryo 2: Antiforgery zorunluluğu (token olmadan POST -> 400)
# ------------------------------------------------------------------------------
s2_login_code="$(curl -sS -D "$TMP_DIR/s2_login.hdr" -o "$TMP_DIR/s2_login.body" -w "%{http_code}" \
    -X POST "$BASE_URL/Account/Login" \
    --data-urlencode "Email=admin@technicalservice.local" \
    --data-urlencode "Password=$DEV_PASS")"
assert_eq "$s2_login_code" "400" "Senaryo 2: Tokensiz POST /Account/Login HTTP 400 dönmeli"

S2_ADMIN_COOKIES="$TMP_DIR/s2_admin.cookies"
s2_admin_login_code="$(login_user "admin@technicalservice.local" "$DEV_PASS" "$S2_ADMIN_COOKIES" "$TMP_DIR/s2_admin_login.hdr" "$TMP_DIR/s2_admin_login.body")"
assert_eq "$s2_admin_login_code" "302" "Senaryo 2: Admin ön girişi HTTP 302 dönmeli"

s2_create_code="$(curl -sS -D "$TMP_DIR/s2_create.hdr" -o "$TMP_DIR/s2_create.body" -w "%{http_code}" \
    -b "$S2_ADMIN_COOKIES" -c "$S2_ADMIN_COOKIES" \
    -X POST "$BASE_URL/Users/Create" \
    --data-urlencode "FirstName=NoToken" \
    --data-urlencode "LastName=User" \
    --data-urlencode "Email=notoken@technicalservice.local" \
    --data-urlencode "Password=$TEST_PASS" \
    --data-urlencode "Role=Technician")"
assert_eq "$s2_create_code" "400" "Senaryo 2: Admin tokensiz POST /Users/Create HTTP 400 dönmeli"
pass "Senaryo 2 — Antiforgery zorunluluğu (POST /Account/Login -> 400, Admin POST /Users/Create -> 400)"

# ------------------------------------------------------------------------------
# Senaryo 3: Yanlış parola reddi
# ------------------------------------------------------------------------------
S3_COOKIES="$TMP_DIR/s3_wrong.cookies"
s3_code="$(login_user "admin@technicalservice.local" "WrongPass999!" "$S3_COOKIES" "$TMP_DIR/s3_wrong.hdr" "$TMP_DIR/s3_wrong.body")"
assert_eq "$s3_code" "200" "Senaryo 3: Yanlış parola POST /Account/Login HTTP 200 dönmeli"
if grep -qi '^Set-Cookie:.*TechnicalService\.Auth=' "$TMP_DIR/s3_wrong.hdr"; then
    fail "Senaryo 3: Yanlış parolada TechnicalService.Auth çerezi verilmemeli"
fi
if ! grep -q "E-posta veya parola hatal" "$TMP_DIR/s3_wrong.body"; then
    fail "Senaryo 3: Yanıt gövdesinde 'E-posta veya parola hatal' hata mesajı bulunamadı"
fi
pass "Senaryo 3 — Yanlış parola reddi (HTTP 200, oturum çerezi yok, 'E-posta veya parola hatal...' mesajı doğrulandı)"

# ------------------------------------------------------------------------------
# Senaryo 4: Admin girişi ve tam erişim
# ------------------------------------------------------------------------------
ADMIN_COOKIES="$TMP_DIR/admin.cookies"
s4_login_code="$(login_user "admin@technicalservice.local" "$DEV_PASS" "$ADMIN_COOKIES" "$TMP_DIR/s4_login.hdr" "$TMP_DIR/s4_login.body")"
s4_login_loc="$(get_header "$TMP_DIR/s4_login.hdr" "Location")"
assert_eq "$s4_login_code" "302" "Senaryo 4: Admin POST /Account/Login HTTP 302 dönmeli"
assert_eq "$s4_login_loc" "/" "Senaryo 4: Admin girişi '/' adresine yönlendirmeli"

s4_auth_cookie="$(grep -i '^Set-Cookie:.*TechnicalService\.Auth=' "$TMP_DIR/s4_login.hdr" | head -n 1 | tr -d '\r' || true)"
if [[ -z "$s4_auth_cookie" ]]; then
    fail "Senaryo 4: TechnicalService.Auth çerezi verilmedi"
fi
if ! printf '%s' "$s4_auth_cookie" | grep -qi 'httponly'; then
    fail "Senaryo 4: TechnicalService.Auth çerezinde HttpOnly bayrağı bulunamadı ($s4_auth_cookie)"
fi

s4_home_code="$(http_get "$BASE_URL/" "$ADMIN_COOKIES" "$TMP_DIR/s4_home.hdr" "$TMP_DIR/s4_home.body")"
assert_eq "$s4_home_code" "200" "Senaryo 4: Admin GET / HTTP 200 dönmeli"

s4_users_code="$(http_get "$BASE_URL/Users" "$ADMIN_COOKIES" "$TMP_DIR/s4_users.hdr" "$TMP_DIR/s4_users.body")"
assert_eq "$s4_users_code" "200" "Senaryo 4: Admin GET /Users HTTP 200 dönmeli"
grep -q "admin@technicalservice.local" "$TMP_DIR/s4_users.body" || fail "Senaryo 4: /Users listesinde admin@technicalservice.local bulunamadı"
grep -q "danisman@technicalservice.local" "$TMP_DIR/s4_users.body" || fail "Senaryo 4: /Users listesinde danisman@technicalservice.local bulunamadı"
grep -q "teknisyen@technicalservice.local" "$TMP_DIR/s4_users.body" || fail "Senaryo 4: /Users listesinde teknisyen@technicalservice.local bulunamadı"

s4_create_code="$(http_get "$BASE_URL/Users/Create" "$ADMIN_COOKIES" "$TMP_DIR/s4_create.hdr" "$TMP_DIR/s4_create.body")"
assert_eq "$s4_create_code" "200" "Senaryo 4: Admin GET /Users/Create HTTP 200 dönmeli"
pass "Senaryo 4 — Admin girişi ve tam erişim (302 /, HttpOnly TechnicalService.Auth, GET / 200, GET /Users 200 [3 kullanıcı], GET /Users/Create 200)"

# ------------------------------------------------------------------------------
# Senaryo 5: Advisor girişi ve yönetici rotasında 403 reddi
# ------------------------------------------------------------------------------
ADVISOR_COOKIES="$TMP_DIR/advisor.cookies"
s5_login_code="$(login_user "danisman@technicalservice.local" "$DEV_PASS" "$ADVISOR_COOKIES" "$TMP_DIR/s5_login.hdr" "$TMP_DIR/s5_login.body")"
s5_login_loc="$(get_header "$TMP_DIR/s5_login.hdr" "Location")"
assert_eq "$s5_login_code" "302" "Senaryo 5: Advisor POST /Account/Login HTTP 302 dönmeli"
assert_eq "$s5_login_loc" "/" "Senaryo 5: Advisor girişi '/' adresine yönlendirmeli"

s5_home_code="$(http_get "$BASE_URL/" "$ADVISOR_COOKIES" "$TMP_DIR/s5_home.hdr" "$TMP_DIR/s5_home.body")"
assert_eq "$s5_home_code" "200" "Senaryo 5: Advisor GET / HTTP 200 dönmeli"

s5_users_code="$(http_get "$BASE_URL/Users" "$ADVISOR_COOKIES" "$TMP_DIR/s5_users.hdr" "$TMP_DIR/s5_users.body")"
s5_users_loc="$(get_header "$TMP_DIR/s5_users.hdr" "Location")"
assert_eq "$s5_users_code" "302" "Senaryo 5: Advisor GET /Users HTTP 302 dönmeli"
assert_contains "$s5_users_loc" "/Account/AccessDenied" "Senaryo 5: Advisor GET /Users /Account/AccessDenied adresine yönlendirmeli"

s5_denied_code="$(http_get "$(resolve_url "$s5_users_loc")" "$ADVISOR_COOKIES" "$TMP_DIR/s5_denied.hdr" "$TMP_DIR/s5_denied.body")"
assert_eq "$s5_denied_code" "403" "Senaryo 5: Advisor /Account/AccessDenied HTTP 403 dönmeli"
pass "Senaryo 5 — Advisor girişi ve admin rotası reddi (GET / 200, GET /Users -> 302 $s5_users_loc -> 403)"

# ------------------------------------------------------------------------------
# Senaryo 6: Technician girişi ve yönetici rotalarında (GET + POST) 403 reddi
# ------------------------------------------------------------------------------
TECH_COOKIES="$TMP_DIR/tech.cookies"
s6_login_code="$(login_user "teknisyen@technicalservice.local" "$DEV_PASS" "$TECH_COOKIES" "$TMP_DIR/s6_login.hdr" "$TMP_DIR/s6_login.body")"
s6_login_loc="$(get_header "$TMP_DIR/s6_login.hdr" "Location")"
assert_eq "$s6_login_code" "302" "Senaryo 6: Technician POST /Account/Login HTTP 302 dönmeli"
assert_eq "$s6_login_loc" "/" "Senaryo 6: Technician girişi '/' adresine yönlendirmeli"

s6_home_code="$(http_get "$BASE_URL/" "$TECH_COOKIES" "$TMP_DIR/s6_home.hdr" "$TMP_DIR/s6_home.body")"
assert_eq "$s6_home_code" "200" "Senaryo 6: Technician GET / HTTP 200 dönmeli"

s6_users_code="$(http_get "$BASE_URL/Users" "$TECH_COOKIES" "$TMP_DIR/s6_users.hdr" "$TMP_DIR/s6_users.body")"
s6_users_loc="$(get_header "$TMP_DIR/s6_users.hdr" "Location")"
assert_eq "$s6_users_code" "302" "Senaryo 6: Technician GET /Users HTTP 302 dönmeli"
assert_contains "$s6_users_loc" "/Account/AccessDenied" "Senaryo 6: Technician GET /Users /Account/AccessDenied adresine yönlendirmeli"

s6_denied_code="$(http_get "$(resolve_url "$s6_users_loc")" "$TECH_COOKIES" "$TMP_DIR/s6_denied.hdr" "$TMP_DIR/s6_denied.body")"
assert_eq "$s6_denied_code" "403" "Senaryo 6: Technician /Account/AccessDenied HTTP 403 dönmeli"

# Extract valid authenticated antiforgery token from Technician's AccessDenied Logout form.
s6_tech_token="$(extract_antiforgery_token "$TMP_DIR/s6_denied.body")"
s6_post_code="$(curl -sS -D "$TMP_DIR/s6_post.hdr" -o "$TMP_DIR/s6_post.body" -w "%{http_code}" \
    -b "$TECH_COOKIES" -c "$TECH_COOKIES" \
    -X POST "$BASE_URL/Users/Create" \
    --data-urlencode "FirstName=Yetkisiz" \
    --data-urlencode "LastName=Deneme" \
    --data-urlencode "Email=yetkisiz@technicalservice.local" \
    --data-urlencode "Password=$TEST_PASS" \
    --data-urlencode "Role=Technician" \
    --data-urlencode "__RequestVerificationToken=$s6_tech_token")"
s6_post_loc="$(get_header "$TMP_DIR/s6_post.hdr" "Location")"
assert_eq "$s6_post_code" "302" "Senaryo 6: Technician POST /Users/Create HTTP 302 dönmeli"
assert_contains "$s6_post_loc" "/Account/AccessDenied" "Senaryo 6: Technician POST /Users/Create /Account/AccessDenied adresine yönlendirmeli"

s6_post_denied_code="$(http_get "$(resolve_url "$s6_post_loc")" "$TECH_COOKIES" "$TMP_DIR/s6_post_denied.hdr" "$TMP_DIR/s6_post_denied.body")"
assert_eq "$s6_post_denied_code" "403" "Senaryo 6: Technician POST /Users/Create sonrası /Account/AccessDenied HTTP 403 dönmeli"
pass "Senaryo 6 — Technician girişi ve admin rotası reddi (GET / 200, GET /Users -> 403, geçerli token ile POST /Users/Create -> 403)"

# ------------------------------------------------------------------------------
# Senaryo 7: Admin yeni kullanıcı oluşturur (Technician) ve yeni kullanıcı giriş yapar
# ------------------------------------------------------------------------------
s7_form_code="$(http_get "$BASE_URL/Users/Create" "$ADMIN_COOKIES" "$TMP_DIR/s7_form.hdr" "$TMP_DIR/s7_form.body")"
assert_eq "$s7_form_code" "200" "Senaryo 7: Admin GET /Users/Create HTTP 200 dönmeli"
s7_token="$(extract_antiforgery_token "$TMP_DIR/s7_form.body")"

s7_create_code="$(curl -sS -D "$TMP_DIR/s7_create.hdr" -o "$TMP_DIR/s7_create.body" -w "%{http_code}" \
    -b "$ADMIN_COOKIES" -c "$ADMIN_COOKIES" \
    -X POST "$BASE_URL/Users/Create" \
    --data-urlencode "FirstName=Gun3" \
    --data-urlencode "LastName=Test" \
    --data-urlencode "Email=$TEST_EMAIL" \
    --data-urlencode "Password=$TEST_PASS" \
    --data-urlencode "Role=Technician" \
    --data-urlencode "__RequestVerificationToken=$s7_token")"
s7_create_loc="$(get_header "$TMP_DIR/s7_create.hdr" "Location")"
assert_eq "$s7_create_code" "302" "Senaryo 7: Admin POST /Users/Create HTTP 302 dönmeli"
assert_eq "$s7_create_loc" "/Users" "Senaryo 7: Admin POST /Users/Create '/Users' adresine yönlendirmeli"

TESTUSER_COOKIES="$TMP_DIR/testuser.cookies"
s7_tu_login_code="$(login_user "$TEST_EMAIL" "$TEST_PASS" "$TESTUSER_COOKIES" "$TMP_DIR/s7_tu_login.hdr" "$TMP_DIR/s7_tu_login.body")"
s7_tu_login_loc="$(get_header "$TMP_DIR/s7_tu_login.hdr" "Location")"
assert_eq "$s7_tu_login_code" "302" "Senaryo 7: Yeni kullanıcı girişi HTTP 302 dönmeli"
assert_eq "$s7_tu_login_loc" "/" "Senaryo 7: Yeni kullanıcı girişi '/' adresine yönlendirmeli"

s7_tu_home_code="$(http_get "$BASE_URL/" "$TESTUSER_COOKIES" "$TMP_DIR/s7_tu_home.hdr" "$TMP_DIR/s7_tu_home.body")"
assert_eq "$s7_tu_home_code" "200" "Senaryo 7: Yeni kullanıcı GET / HTTP 200 dönmeli"

s7_tu_users_code="$(http_get "$BASE_URL/Users" "$TESTUSER_COOKIES" "$TMP_DIR/s7_tu_users.hdr" "$TMP_DIR/s7_tu_users.body")"
s7_tu_users_loc="$(get_header "$TMP_DIR/s7_tu_users.hdr" "Location")"
assert_eq "$s7_tu_users_code" "302" "Senaryo 7: Yeni Technician kullanıcı GET /Users HTTP 302 dönmeli"
assert_contains "$s7_tu_users_loc" "/Account/AccessDenied" "Senaryo 7: Yeni Technician GET /Users /Account/AccessDenied adresine yönlendirmeli"

s7_tu_denied_code="$(http_get "$(resolve_url "$s7_tu_users_loc")" "$TESTUSER_COOKIES" "$TMP_DIR/s7_tu_denied.hdr" "$TMP_DIR/s7_tu_denied.body")"
assert_eq "$s7_tu_denied_code" "403" "Senaryo 7: Yeni Technician /Account/AccessDenied HTTP 403 dönmeli"
pass "Senaryo 7 — Admin yeni kullanıcı oluşturdu ($TEST_EMAIL, Technician) ve yeni kullanıcı giriş/403 erişimi doğrulandı"

# ------------------------------------------------------------------------------
# Senaryo 8: Admin yeni kullanıcının rolünü değiştirir (Technician -> Advisor)
# ------------------------------------------------------------------------------
TEST_USER_ID="$(run_psql_scalar "SELECT \"Id\" FROM \"AspNetUsers\" WHERE \"Email\" = '$TEST_EMAIL';")"
if [[ -z "$TEST_USER_ID" ]]; then
    fail "Senaryo 8: $TEST_EMAIL veritabanında bulunamadı"
fi

s8_list_code="$(http_get "$BASE_URL/Users" "$ADMIN_COOKIES" "$TMP_DIR/s8_list.hdr" "$TMP_DIR/s8_list.body")"
assert_eq "$s8_list_code" "200" "Senaryo 8: Admin GET /Users HTTP 200 dönmeli"
s8_token="$(extract_antiforgery_token "$TMP_DIR/s8_list.body")"

s8_assign_code="$(curl -sS -D "$TMP_DIR/s8_assign.hdr" -o "$TMP_DIR/s8_assign.body" -w "%{http_code}" \
    -b "$ADMIN_COOKIES" -c "$ADMIN_COOKIES" \
    -X POST "$BASE_URL/Users/AssignRole" \
    --data-urlencode "UserId=$TEST_USER_ID" \
    --data-urlencode "Role=Advisor" \
    --data-urlencode "__RequestVerificationToken=$s8_token")"
s8_assign_loc="$(get_header "$TMP_DIR/s8_assign.hdr" "Location")"
assert_eq "$s8_assign_code" "302" "Senaryo 8: Admin POST /Users/AssignRole HTTP 302 dönmeli"
assert_eq "$s8_assign_loc" "/Users" "Senaryo 8: Admin POST /Users/AssignRole '/Users' adresine yönlendirmeli"

s8_db_roles="$(run_psql_scalar "
    SELECT COALESCE(string_agg(r.\"Name\", ',' ORDER BY r.\"Name\"), '')
    FROM \"AspNetUserRoles\" ur
    JOIN \"AspNetRoles\" r ON r.\"Id\" = ur.\"RoleId\"
    WHERE ur.\"UserId\" = '$TEST_USER_ID';
")"
assert_eq "$s8_db_roles" "Advisor" "Senaryo 8: PostgreSQL AspNetUserRoles yalnızca 'Advisor' rolünü içermeli"
pass "Senaryo 8 — Rol değişikliği doğrulandı ($TEST_EMAIL: Technician -> Advisor, PostgreSQL rolü: '$s8_db_roles')"

# ------------------------------------------------------------------------------
# Senaryo 9: Pasif kullanıcı zorunluluğu (açık oturum iptali + tekrar giriş reddi + self-deactivation)
# ------------------------------------------------------------------------------
# Rol değişimi SecurityStamp yenilediği için yeni aktif oturum aç ve GET / -> 200 doğrula.
TESTUSER_ACTIVE_COOKIES="$TMP_DIR/testuser_active.cookies"
s9_relogin_ok="$(login_user "$TEST_EMAIL" "$TEST_PASS" "$TESTUSER_ACTIVE_COOKIES" "$TMP_DIR/s9_relogin_ok.hdr" "$TMP_DIR/s9_relogin_ok.body")"
assert_eq "$s9_relogin_ok" "302" "Senaryo 9: Rol değişimi sonrası test kullanıcısı yeniden giriş yapabilmeli"
s9_active_home="$(http_get "$BASE_URL/" "$TESTUSER_ACTIVE_COOKIES" "$TMP_DIR/s9_active_home.hdr" "$TMP_DIR/s9_active_home.body")"
assert_eq "$s9_active_home" "200" "Senaryo 9: Pasifleştirme öncesi test kullanıcısı GET / HTTP 200 dönmeli"

s9_list_code="$(http_get "$BASE_URL/Users" "$ADMIN_COOKIES" "$TMP_DIR/s9_list.hdr" "$TMP_DIR/s9_list.body")"
assert_eq "$s9_list_code" "200" "Senaryo 9: Admin GET /Users HTTP 200 dönmeli"
s9_deact_token="$(extract_antiforgery_token "$TMP_DIR/s9_list.body")"

s9_deact_code="$(curl -sS -D "$TMP_DIR/s9_deact.hdr" -o "$TMP_DIR/s9_deact.body" -w "%{http_code}" \
    -b "$ADMIN_COOKIES" -c "$ADMIN_COOKIES" \
    -X POST "$BASE_URL/Users/Deactivate/$TEST_USER_ID" \
    --data-urlencode "__RequestVerificationToken=$s9_deact_token")"
s9_deact_loc="$(get_header "$TMP_DIR/s9_deact.hdr" "Location")"
assert_eq "$s9_deact_code" "302" "Senaryo 9: Admin POST /Users/Deactivate/{id} HTTP 302 dönmeli"
assert_eq "$s9_deact_loc" "/Users" "Senaryo 9: Admin POST /Users/Deactivate/{id} '/Users' adresine yönlendirmeli"

# (9a) Açık çerezin bir sonraki istekte anında reddedilmesi
s9a_code="$(http_get "$BASE_URL/" "$TESTUSER_ACTIVE_COOKIES" "$TMP_DIR/s9a.hdr" "$TMP_DIR/s9a.body")"
s9a_loc="$(get_header "$TMP_DIR/s9a.hdr" "Location")"
assert_eq "$s9a_code" "302" "Senaryo 9a: Pasifleştirilen kullanıcının açık çerezi bir sonraki GET / isteğinde HTTP 302 ile düşmeli"
assert_contains "$s9a_loc" "/Account/Login" "Senaryo 9a: Pasifleştirilen kullanıcı /Account/Login adresine yönlendirilmeli"

# (9b) Pasif kullanıcının doğru parolayla tekrar girişinin engellenmesi
TESTUSER_BLOCKED_COOKIES="$TMP_DIR/testuser_blocked.cookies"
s9b_code="$(login_user "$TEST_EMAIL" "$TEST_PASS" "$TESTUSER_BLOCKED_COOKIES" "$TMP_DIR/s9b.hdr" "$TMP_DIR/s9b.body")"
assert_eq "$s9b_code" "200" "Senaryo 9b: Pasif kullanıcı POST /Account/Login HTTP 200 dönmeli"
if grep -qi '^Set-Cookie:.*TechnicalService\.Auth=' "$TMP_DIR/s9b.hdr"; then
    fail "Senaryo 9b: Pasif kullanıcıya TechnicalService.Auth çerezi verilmemeli"
fi
if ! grep -qi "pasif" "$TMP_DIR/s9b.body"; then
    fail "Senaryo 9b: Pasif kullanıcı yanıt gövdesinde 'pasif' ifadesi bulunamadı"
fi

# (9c) Admin kendi hesabını pasifleştirememeli (self-deactivation guard)
ADMIN_USER_ID="$(run_psql_scalar "SELECT \"Id\" FROM \"AspNetUsers\" WHERE \"Email\" = 'admin@technicalservice.local';")"
s9c_list_code="$(http_get "$BASE_URL/Users" "$ADMIN_COOKIES" "$TMP_DIR/s9c_list.hdr" "$TMP_DIR/s9c_list.body")"
assert_eq "$s9c_list_code" "200" "Senaryo 9c: Admin GET /Users HTTP 200 dönmeli"
s9c_token="$(extract_antiforgery_token "$TMP_DIR/s9c_list.body")"

s9c_code="$(curl -sS -D "$TMP_DIR/s9c.hdr" -o "$TMP_DIR/s9c.body" -w "%{http_code}" \
    -b "$ADMIN_COOKIES" -c "$ADMIN_COOKIES" \
    -X POST "$BASE_URL/Users/Deactivate/$ADMIN_USER_ID" \
    --data-urlencode "__RequestVerificationToken=$s9c_token")"
s9c_loc="$(get_header "$TMP_DIR/s9c.hdr" "Location")"
assert_eq "$s9c_code" "302" "Senaryo 9c: Admin self-deactivation POST HTTP 302 dönmeli"
assert_eq "$s9c_loc" "/Users" "Senaryo 9c: Admin self-deactivation '/Users' adresine yönlendirmeli"

s9c_admin_active="$(run_psql_scalar "SELECT \"IsActive\" FROM \"AspNetUsers\" WHERE \"Id\" = '$ADMIN_USER_ID';")"
assert_eq "$s9c_admin_active" "t" "Senaryo 9c: Admin hesabı self-deactivation sonrası hâlâ IsActive=true olmalı"
pass "Senaryo 9 — Pasif kullanıcı zorunluluğu doğrulandı (9a açık çerez anında 302 /Account/Login, 9b tekrar giriş reddi 'pasif', 9c Admin self-deactivation koruması IsActive=t)"

# ------------------------------------------------------------------------------
# Senaryo 10: POST /Account/Logout oturum iptali
# ------------------------------------------------------------------------------
s10_list_code="$(http_get "$BASE_URL/Users" "$ADMIN_COOKIES" "$TMP_DIR/s10_list.hdr" "$TMP_DIR/s10_list.body")"
assert_eq "$s10_list_code" "200" "Senaryo 10: Çıkış öncesi Admin GET /Users HTTP 200 dönmeli"
s10_token="$(extract_antiforgery_token "$TMP_DIR/s10_list.body")"

s10_logout_code="$(curl -sS -D "$TMP_DIR/s10_logout.hdr" -o "$TMP_DIR/s10_logout.body" -w "%{http_code}" \
    -b "$ADMIN_COOKIES" -c "$ADMIN_COOKIES" \
    -X POST "$BASE_URL/Account/Logout" \
    --data-urlencode "__RequestVerificationToken=$s10_token")"
s10_logout_loc="$(get_header "$TMP_DIR/s10_logout.hdr" "Location")"
assert_eq "$s10_logout_code" "302" "Senaryo 10: POST /Account/Logout HTTP 302 dönmeli"
assert_contains "$s10_logout_loc" "/Account/Login" "Senaryo 10: POST /Account/Logout /Account/Login adresine yönlendirmeli"

s10_after_code="$(http_get "$BASE_URL/" "$ADMIN_COOKIES" "$TMP_DIR/s10_after.hdr" "$TMP_DIR/s10_after.body")"
s10_after_loc="$(get_header "$TMP_DIR/s10_after.hdr" "Location")"
assert_eq "$s10_after_code" "302" "Senaryo 10: Çıkış sonrası GET / HTTP 302 dönmeli"
assert_contains "$s10_after_loc" "/Account/Login" "Senaryo 10: Çıkış sonrası GET / /Account/Login adresine yönlendirmeli"
pass "Senaryo 10 — POST /Account/Logout oturum iptali (302 $s10_logout_loc, ardından GET / -> 302 $s10_after_loc)"

echo "=== ÖZET: $PASS_COUNT/10 senaryo BAŞARILI, $FAIL_COUNT başarısız ==="
