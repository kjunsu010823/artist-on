"""Run a local-only Hub preview with its own MySQL 8.4 data directory (Windows, Python 3)."""
import argparse
import json
import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import sys
import time

TOOL = Path(__file__).resolve().parent
SCHEMA = TOOL.parents[1] / "docs/05-data/schema.sql"
DEFAULT_STATE = Path(os.environ.get("LOCALAPPDATA", Path.home())) / "MusicTycoon" / "HubPreview"
DB_PORT = 33346
HTTP_PORT = 18786


def available(port):
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", port))


def mysql_tools():
    cli = shutil.which("mysql")
    if not cli:
        raise RuntimeError("Add the MySQL 8.4 bin directory to PATH.")
    return Path(cli).parent


def credentials(state):
    marker = state / "hub-preview.json"
    if marker.exists():
        return json.loads(marker.read_text(encoding="utf-8"))
    if state.exists() and any(state.iterdir()):
        raise RuntimeError("Choose an empty --state directory for a new preview.")
    state.mkdir(parents=True, exist_ok=True)
    identity = subprocess.check_output(["whoami"], text=True).strip()
    subprocess.run(["icacls", str(state), "/inheritance:r", "/grant:r", identity + ":(OI)(CI)F"],
                   check=True, stdout=subprocess.DEVNULL)
    config = {"rootPassword": secrets.token_hex(32), "readerPassword": secrets.token_hex(32)}
    marker.write_text(json.dumps(config), encoding="utf-8")
    (state / "client.cnf").write_text(
        f"[client]\nprotocol=TCP\nhost=127.0.0.1\nport={DB_PORT}\nuser=root\npassword={config['rootPassword']}\n",
        encoding="utf-8")
    return config


def run_preview(state):
    available(DB_PORT)
    available(HTTP_PORT)
    tools = mysql_tools()
    subprocess.run([str(TOOL / "gradlew.bat"), "--console=plain", "bootJar"], cwd=TOOL, check=True)
    config = credentials(state)
    data = state / "mysql-data"
    ready = state / "initialized"
    init = state / "initialize-users.sql"
    server = None
    db = None
    cli = [str(tools / "mysql.exe"), "--defaults-extra-file=" + str(state / "client.cnf"),
           "--default-character-set=utf8mb4", "--batch", "--skip-column-names"]
    stop_request = state / "stop-request"
    stop_request.unlink(missing_ok=True)
    # The launcher owns both processes. Never stop a process by a cached PID.
    try:
        db_args = [str(tools / "mysqld.exe"), "--no-defaults", "--datadir=" + str(data)]
        if not ready.exists():
            if data.exists():
                raise RuntimeError("Initialization was interrupted. Select a new empty --state directory.")
            data.mkdir()
            with (state / "db-init.log").open("wb") as log:
                subprocess.run(db_args + ["--initialize-insecure", "--console"], stdout=log, stderr=log, check=True)
            init.write_text(
                f"ALTER USER 'root'@'localhost' IDENTIFIED BY '{config['rootPassword']}';\n"
                f"CREATE USER 'hub_reader'@'127.0.0.1' IDENTIFIED BY '{config['readerPassword']}';\n"
                "GRANT SELECT ON music_agency_erd.* TO 'hub_reader'@'127.0.0.1';\n", encoding="utf-8")
            db_args.append("--init-file=" + init.as_posix())
        with (state / "db.log").open("wb") as log:
            db = subprocess.Popen(db_args + ["--bind-address=127.0.0.1", f"--port={DB_PORT}",
                                             "--mysqlx=OFF", "--console"], stdout=log, stderr=log,
                                  creationflags=subprocess.CREATE_NO_WINDOW)
        for _ in range(150):
            if db.poll() is not None:
                raise RuntimeError("MySQL stopped. See db.log.")
            if subprocess.run(cli + ["--execute=SELECT 1"], stdout=subprocess.DEVNULL,
                              stderr=subprocess.DEVNULL).returncode == 0:
                break
            time.sleep(.2)
        else:
            raise RuntimeError("MySQL did not start. See db.log.")
        init.unlink(missing_ok=True)
        if not ready.exists():
            for source in (SCHEMA, TOOL / "fixtures.sql"):
                with source.open("rb") as sql:
                    subprocess.run(cli, stdin=sql, check=True)
            ready.touch()
        child_env = dict(os.environ, HUB_PREVIEW_DB_PASSWORD=config["readerPassword"])
        with (state / "http.log").open("wb") as log:
            server = subprocess.Popen(["java", "-jar", str(TOOL / "build/libs/hub-preview.jar")],
                                      env=child_env, stdout=log, stderr=log,
                                      creationflags=subprocess.CREATE_NO_WINDOW)
        for _ in range(120):
            if server.poll() is not None:
                raise RuntimeError("Spring stopped. See http.log.")
            try:
                with socket.create_connection(("127.0.0.1", HTTP_PORT), timeout=.2):
                    break
            except OSError:
                time.sleep(.25)
        else:
            raise RuntimeError("Spring did not start. See http.log.")
        (state / "running").touch()
        print(f"Hub preview: http://127.0.0.1:{HTTP_PORT}  (Ctrl+C to stop)", flush=True)
        while not stop_request.exists() and server.poll() is None and db.poll() is None:
            time.sleep(.5)
        if not stop_request.exists():
            raise RuntimeError("A preview process exited. See http.log and db.log.")
    finally:
        if server is not None and server.poll() is None:
            server.terminate()
            server.wait(timeout=20)
        if db is not None and db.poll() is None:
            admin = [str(tools / "mysqladmin.exe"), cli[1], "shutdown"]
            try:
                subprocess.run(admin, timeout=20, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                db.wait(timeout=15)
            except subprocess.TimeoutExpired:
                db.terminate()
                db.wait(timeout=10)
        init.unlink(missing_ok=True)
        stop_request.unlink(missing_ok=True)
        (state / "running").unlink(missing_ok=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=["start", "stop"])
    parser.add_argument("--state", type=Path, default=DEFAULT_STATE, help="dedicated local preview data directory")
    args = parser.parse_args()
    state = args.state.resolve()
    if args.command == "stop":
        if (state / "hub-preview.json").is_file() and (state / "running").is_file():
            (state / "stop-request").touch()
            print("Stop requested.")
        else:
            print("This directory does not contain a running preview.")
    else:
        run_preview(state)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        print("Preview stopped.")
    except (OSError, RuntimeError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
