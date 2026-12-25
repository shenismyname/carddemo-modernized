#!/usr/bin/env bash
set -euo pipefail

GATEWAY_URL="${CARDDEMO_GATEWAY_URL:-http://localhost:5000}"
GATEWAY_URL="${GATEWAY_URL%/}"
USER_ID="${CARDDEMO_E2E_USER_ID:-${Identity__BootstrapAdmin__UserId:-ADMIN001}}"
PASSWORD="${CARDDEMO_E2E_PASSWORD:-${Identity__BootstrapAdmin__Password:-}}"
TIMEOUT_SECONDS="${CARDDEMO_E2E_TIMEOUT_SECONDS:-30}"
CHECK_SERVICE_PORTS="${CARDDEMO_E2E_CHECK_SERVICE_PORTS:-true}"

if ! command -v curl >/dev/null 2>&1; then
  echo "ERROR: curl is required." >&2
  exit 1
fi

if ! command -v jq >/dev/null 2>&1; then
  echo "ERROR: jq is required." >&2
  exit 1
fi

if [ -z "${PASSWORD}" ]; then
  echo "ERROR: Set CARDDEMO_E2E_PASSWORD or Identity__BootstrapAdmin__Password before running this script." >&2
  exit 1
fi

case "${GATEWAY_URL}" in
  https://*)
    ;;
  http://localhost|http://localhost:*|http://127.0.0.1|http://127.0.0.1:*|http://\[::1\]|http://\[::1\]:*)
    ;;
  *)
    echo "ERROR: Refusing to send credentials over plaintext HTTP to non-loopback gateway '${GATEWAY_URL}'. Use https:// for remote targets." >&2
    exit 1
    ;;
esac

RESP_BODY=""
RESP_CODE=""
CURL_AUTH_CFG=""

cleanup() {
  if [ -n "${CURL_AUTH_CFG}" ] && [ -f "${CURL_AUTH_CFG}" ]; then
    rm -f "${CURL_AUTH_CFG}"
  fi
}
trap cleanup EXIT

set_bearer_token() {
  local token="$1"
  if [[ ! "${token}" =~ ^[A-Za-z0-9._~+/-]+=*$ ]]; then
    echo "ERROR: Received invalid characters in bearer token from gateway." >&2
    exit 1
  fi
  if [ -z "${CURL_AUTH_CFG}" ]; then
    CURL_AUTH_CFG="$(mktemp)"
    chmod 600 "${CURL_AUTH_CFG}"
  fi
  printf 'header = "Authorization: Bearer %s"\n' "${token}" > "${CURL_AUTH_CFG}"
}

http_request() {
  local method="$1"
  local url="$2"
  local body="${3:-}"
  local max_time="${4:-15}"
  local tmp
  tmp="$(mktemp)"
  chmod 600 "${tmp}"

  local connect_timeout=5
  if [ "${max_time}" -lt "${connect_timeout}" ]; then
    connect_timeout="${max_time}"
  fi

  local args=(-sS --connect-timeout "${connect_timeout}" --max-time "${max_time}" -o "${tmp}" -w "%{http_code}" -X "${method}" "${url}")
  if [ -n "${CURL_AUTH_CFG}" ] && [ -s "${CURL_AUTH_CFG}" ]; then
    args+=(-K "${CURL_AUTH_CFG}")
  fi

  if [ -n "${body}" ]; then
    args+=(-H "Content-Type: application/json" --data-binary @-)
    RESP_CODE="$(printf '%s' "${body}" | curl "${args[@]}")"
  else
    RESP_CODE="$(curl "${args[@]}")"
  fi
  RESP_BODY="$(cat "${tmp}")"
  rm -f "${tmp}"
}

remaining_seconds() {
  local deadline="$1"
  local rem=$((deadline - SECONDS))
  if [ "${rem}" -lt 1 ]; then
    echo 1
  elif [ "${rem}" -gt 10 ]; then
    echo 10
  else
    echo "${rem}"
  fi
}

assert_status() {
  local expected="$1"
  local label="$2"
  if [ "${RESP_CODE}" != "${expected}" ]; then
    echo "FAIL [${label}]: expected HTTP ${expected}, got ${RESP_CODE}. Body: ${RESP_BODY}" >&2
    exit 1
  fi
}

echo "==> 1. Checking /health endpoints"
http_request GET "${GATEWAY_URL}/health"
assert_status 200 "Gateway /health"

if [ "${CHECK_SERVICE_PORTS}" = "true" ]; then
  for port in 5001 5002 5003 5004 5005 5006; do
    http_request GET "http://localhost:${port}/health"
    assert_status 200 "Service :${port}/health"
  done
fi

echo "==> 2. Authenticating via POST /api/auth/login"
LOGIN_PAYLOAD="$(CARDDEMO_SMOKE_PW="${PASSWORD}" jq -nc --arg u "${USER_ID}" '{userId: $u, password: env.CARDDEMO_SMOKE_PW}')"
http_request POST "${GATEWAY_URL}/api/auth/login" "${LOGIN_PAYLOAD}"
assert_status 200 "POST /api/auth/login"
set_bearer_token "$(printf '%s' "${RESP_BODY}" | jq -er '.accessToken')"

http_request GET "${GATEWAY_URL}/api/auth/me"
assert_status 200 "GET /api/auth/me"

echo "==> 3. Creating customer via POST /api/customers"
http_request POST "${GATEWAY_URL}/api/customers" \
  '{"firstName":"Smoke","lastName":"Tester","stateCd":"CA","countryCd":"USA","zip":"94105","priCardHolderInd":"Y","ficoScore":750}'
assert_status 201 "POST /api/customers"
CUST_ID="$(printf '%s' "${RESP_BODY}" | jq -er '.custId')"
echo "    Created customer: ${CUST_ID}"

echo "==> 4. Creating account via POST /api/accounts"
http_request POST "${GATEWAY_URL}/api/accounts" \
  '{"activeStatus":"Y","currBal":0,"creditLimit":5000,"cashCreditLimit":1000,"openDate":"2026-01-01","expirationDate":"2030-12-31","currCycCredit":0,"currCycDebit":0,"addrZip":"94105","groupId":"SMOKEGRP"}'
assert_status 201 "POST /api/accounts"
ACCT_ID="$(printf '%s' "${RESP_BODY}" | jq -er '.acctId')"
echo "    Created account: ${ACCT_ID}"

echo "==> 5. Creating card and xref via POST /api/cards & PUT /api/cards/{cardNum}/xref"
CARD_SUFFIX="$(od -An -N6 -tu8 /dev/urandom | tr -d ' ' | awk '{printf "%012d", $1 % 900000000000 + 100000000000}')"
CARD_NUM="4000${CARD_SUFFIX}"
CARD_PAYLOAD="$(jq -nc --arg c "${CARD_NUM}" --argjson a "${ACCT_ID}" \
  '{cardNum:$c,acctId:$a,cvvCd:456,embossedName:"SMOKE TESTER",expirationDate:"2030-12-31",activeStatus:"Y"}')"
http_request POST "${GATEWAY_URL}/api/cards" "${CARD_PAYLOAD}"
assert_status 201 "POST /api/cards"

XREF_PAYLOAD="$(jq -nc --argjson cust "${CUST_ID}" --argjson acct "${ACCT_ID}" '{custId:$cust,acctId:$acct}')"
http_request PUT "${GATEWAY_URL}/api/cards/${CARD_NUM}/xref" "${XREF_PAYLOAD}"
assert_status 200 "PUT /api/cards/${CARD_NUM}/xref"
echo "    Created card + xref: ${CARD_NUM}"

echo "==> 6. Polling Card API account_projection for account ${ACCT_ID}"
deadline=$((SECONDS + TIMEOUT_SECONDS))
while true; do
  http_request GET "${GATEWAY_URL}/api/cards/accounts/${ACCT_ID}/projection" "" "$(remaining_seconds "${deadline}")"
  if [ "${RESP_CODE}" = "200" ]; then
    proj_status="$(printf '%s' "${RESP_BODY}" | jq -r '.status // empty')"
    proj_group="$(printf '%s' "${RESP_BODY}" | jq -r '.groupId // empty')"
    if [ "${proj_status}" = "Y" ] && [ "${proj_group}" = "SMOKEGRP" ]; then
      echo "    account_projection synced."
      break
    fi
  fi
  if [ "${SECONDS}" -ge "${deadline}" ]; then
    echo "FAIL [account_projection]: timed out after ${TIMEOUT_SECONDS}s (last HTTP ${RESP_CODE}: ${RESP_BODY})" >&2
    exit 1
  fi
  sleep 0.25
done

echo "==> 7. Polling card_projection sync and posting transaction via POST /api/transactions"
TRAN_PAYLOAD="$(jq -nc --arg c "${CARD_NUM}" --argjson a "${ACCT_ID}" \
  '{cardNum:$c,acctId:$a,typeCd:"01",catCd:1,source:"SMOKE",description:"Curl E2E smoke purchase",amt:125.50,merchantId:1001,merchantName:"SMOKE MERCHANT",merchantCity:"SINGAPORE",merchantZip:"018956"}')"
deadline=$((SECONDS + TIMEOUT_SECONDS))
TRAN_ID=""
while true; do
  http_request POST "${GATEWAY_URL}/api/transactions" "${TRAN_PAYLOAD}" "$(remaining_seconds "${deadline}")"
  if [ "${RESP_CODE}" = "201" ]; then
    TRAN_ID="$(printf '%s' "${RESP_BODY}" | jq -er '.tranId')"
    echo "    Posted transaction: ${TRAN_ID}"
    break
  elif [ "${RESP_CODE}" = "400" ] && printf '%s' "${RESP_BODY}" | grep -qi "card projection"; then
    if [ "${SECONDS}" -ge "${deadline}" ]; then
      echo "FAIL [card_projection]: timed out after ${TIMEOUT_SECONDS}s (${RESP_BODY})" >&2
      exit 1
    fi
    sleep 0.25
  else
    echo "FAIL [POST /api/transactions]: unexpected HTTP ${RESP_CODE}: ${RESP_BODY}" >&2
    exit 1
  fi
done

echo "==> 8. Polling Account API until currBal=125.50 and currCycCredit=125.50"
deadline=$((SECONDS + TIMEOUT_SECONDS))
while true; do
  http_request GET "${GATEWAY_URL}/api/accounts/${ACCT_ID}" "" "$(remaining_seconds "${deadline}")"
  assert_status 200 "GET /api/accounts/${ACCT_ID}"
  if printf '%s' "${RESP_BODY}" | jq -e '.currBal == 125.5 and .currCycCredit == 125.5' >/dev/null; then
    echo "    Account balance updated to 125.50 (currCycCredit=125.50)."
    break
  fi
  if [ "${SECONDS}" -ge "${deadline}" ]; then
    echo "FAIL [account balance update]: timed out after ${TIMEOUT_SECONDS}s (${RESP_BODY})" >&2
    exit 1
  fi
  sleep 0.25
done

echo "==> 9. Submitting bill payment via POST /api/payments"
PAYMENT_PAYLOAD="$(jq -nc --argjson a "${ACCT_ID}" '{acctId:$a}')"
deadline=$((SECONDS + TIMEOUT_SECONDS))
PAYMENT_ID=""
PAYMENT_TRAN_ID=""
while true; do
  http_request POST "${GATEWAY_URL}/api/payments" "${PAYMENT_PAYLOAD}" "$(remaining_seconds "${deadline}")"
  if [ "${RESP_CODE}" = "201" ]; then
    PAYMENT_ID="$(printf '%s' "${RESP_BODY}" | jq -er '.paymentId')"
    PAYMENT_TRAN_ID="$(printf '%s' "${RESP_BODY}" | jq -er '.tranId')"
    echo "    Submitted payment: ${PAYMENT_ID} (tranId=${PAYMENT_TRAN_ID})"
    break
  elif [ "${RESP_CODE}" = "404" ] || [ "${RESP_CODE}" = "400" ]; then
    if [ "${SECONDS}" -ge "${deadline}" ]; then
      echo "FAIL [POST /api/payments]: timed out after ${TIMEOUT_SECONDS}s (HTTP ${RESP_CODE}: ${RESP_BODY})" >&2
      exit 1
    fi
    sleep 0.25
  else
    echo "FAIL [POST /api/payments]: unexpected HTTP ${RESP_CODE}: ${RESP_BODY}" >&2
    exit 1
  fi
done

echo "==> 10. Polling Account API for currBal=0 and Payment API for status=CONFIRMED"
deadline=$((SECONDS + TIMEOUT_SECONDS))
while true; do
  http_request GET "${GATEWAY_URL}/api/accounts/${ACCT_ID}" "" "$(remaining_seconds "${deadline}")"
  assert_status 200 "GET /api/accounts/${ACCT_ID}"
  if printf '%s' "${RESP_BODY}" | jq -e '.currBal == 0' >/dev/null; then
    echo "    Account balance reduced to 0.00."
    break
  fi
  if [ "${SECONDS}" -ge "${deadline}" ]; then
    echo "FAIL [balance reduction]: timed out after ${TIMEOUT_SECONDS}s (${RESP_BODY})" >&2
    exit 1
  fi
  sleep 0.25
done

deadline=$((SECONDS + TIMEOUT_SECONDS))
while true; do
  http_request GET "${GATEWAY_URL}/api/payments/${PAYMENT_ID}" "" "$(remaining_seconds "${deadline}")"
  assert_status 200 "GET /api/payments/${PAYMENT_ID}"
  if printf '%s' "${RESP_BODY}" | jq -e '.status == "CONFIRMED"' >/dev/null; then
    echo "    Payment ${PAYMENT_ID} confirmed."
    break
  fi
  if [ "${SECONDS}" -ge "${deadline}" ]; then
    echo "FAIL [payment confirmation]: timed out after ${TIMEOUT_SECONDS}s (${RESP_BODY})" >&2
    exit 1
  fi
  sleep 0.25
done

echo "==> 11. Polling Reporting API GET /api/reports/transactions?acctId=${ACCT_ID}&preset=monthly"
deadline=$((SECONDS + TIMEOUT_SECONDS))
while true; do
  http_request GET "${GATEWAY_URL}/api/reports/transactions?acctId=${ACCT_ID}&preset=monthly" "" "$(remaining_seconds "${deadline}")"
  assert_status 200 "GET /api/reports/transactions"
  if printf '%s' "${RESP_BODY}" | jq -e \
    --arg t "${TRAN_ID}" \
    --arg p "${PAYMENT_TRAN_ID}" \
    '(.items | any(.tranId == $t and .eventSource == "transaction.posted" and .amt == 125.5)) and (.items | any(.tranId == $p and .eventSource == "payment.billpaid" and .amt == 125.5))' >/dev/null; then
    echo "    Reporting API returned both transaction.posted (${TRAN_ID}) and payment.billpaid (${PAYMENT_TRAN_ID})."
    break
  fi
  if [ "${SECONDS}" -ge "${deadline}" ]; then
    echo "FAIL [reporting transactions]: timed out after ${TIMEOUT_SECONDS}s (${RESP_BODY})" >&2
    exit 1
  fi
  sleep 0.25
done

echo "SUCCESS: Full CardDemo E2E smoke flow passed through ${GATEWAY_URL}."
