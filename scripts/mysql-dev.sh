#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")/.." && pwd)"
MYSQL_BIN="${MYSQL_BIN:-/opt/homebrew/opt/mysql@8.4/bin}"
MYSQL_BASE="${MYSQL_BASE:-/opt/homebrew/opt/mysql@8.4}"
DATA_DIR="$ROOT_DIR/Run/mysql-data"
PORT="${CRYSTAL_MYSQL_PORT:-3306}"
PID_FILE="$DATA_DIR/mysqld.pid"
SOCK_FILE="$DATA_DIR/mysql.sock"
ERR_FILE="$DATA_DIR/mysqld.err"

cmd="${1:-status}"

start_mysql() {
  mkdir -p "$DATA_DIR"
  if [ -f "$PID_FILE" ] && kill -0 "$(cat "$PID_FILE")" 2>/dev/null; then
    echo "MySQL already running (pid $(cat "$PID_FILE"), datadir $DATA_DIR)"
    return 0
  fi
  if [ ! -d "$DATA_DIR/mysql" ]; then
    "$MYSQL_BIN/mysqld" --initialize-insecure --datadir="$DATA_DIR" --basedir="$MYSQL_BASE"
  fi
  nohup "$MYSQL_BIN/mysqld" \
    --datadir="$DATA_DIR" \
    --basedir="$MYSQL_BASE" \
    --bind-address=127.0.0.1 \
    --port="$PORT" \
    --socket="$SOCK_FILE" \
    --pid-file="$PID_FILE" \
    --log-error="$ERR_FILE" \
    --mysqlx=0 \
    >/dev/null 2>&1 &
  for _ in $(seq 1 20); do
    if "$MYSQL_BIN/mysql" -h 127.0.0.1 -P "$PORT" -u root -e "SELECT 1;" >/dev/null 2>&1; then
      break
    fi
    sleep 0.5
  done
  "$MYSQL_BIN/mysql" -h 127.0.0.1 -P "$PORT" -u root -e "
    CREATE DATABASE IF NOT EXISTS crystal_mir2 CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
    CREATE USER IF NOT EXISTS 'crystal'@'127.0.0.1' IDENTIFIED BY 'crystal_dev';
    CREATE USER IF NOT EXISTS 'crystal'@'localhost' IDENTIFIED BY 'crystal_dev';
    GRANT ALL PRIVILEGES ON crystal_mir2.* TO 'crystal'@'127.0.0.1';
    GRANT ALL PRIVILEGES ON crystal_mir2.* TO 'crystal'@'localhost';
    FLUSH PRIVILEGES;
  "
  echo "MySQL 8.4 started on 127.0.0.1:$PORT (datadir $DATA_DIR)"
}

stop_mysql() {
  if [ -f "$PID_FILE" ] && kill -0 "$(cat "$PID_FILE")" 2>/dev/null; then
    "$MYSQL_BIN/mysqladmin" -h 127.0.0.1 -P "$PORT" -u root shutdown
    echo "MySQL stopped"
  else
    echo "MySQL not running"
  fi
}

status_mysql() {
  if [ -f "$PID_FILE" ] && kill -0 "$(cat "$PID_FILE")" 2>/dev/null; then
    "$MYSQL_BIN/mysql" -h 127.0.0.1 -P "$PORT" -u crystal -pcrystal_dev crystal_mir2 -e "SELECT VERSION() AS version, @@datadir AS datadir;" 2>/dev/null
  else
    echo "MySQL stopped (datadir $DATA_DIR)"
    return 1
  fi
}

case "$cmd" in
  start) start_mysql ;;
  stop) stop_mysql ;;
  restart) stop_mysql; start_mysql ;;
  status) status_mysql ;;
  cli) exec "$MYSQL_BIN/mysql" -h 127.0.0.1 -P "$PORT" -u crystal -pcrystal_dev crystal_mir2 ;;
  *) echo "Usage: $0 {start|stop|restart|status|cli}" >&2; exit 2 ;;
esac
