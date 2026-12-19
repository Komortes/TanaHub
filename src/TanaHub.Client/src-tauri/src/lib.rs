use serde::Deserialize;
use serde_json::{json, Value};
use std::{
    io::{BufRead, BufReader, Read, Write},
    path::PathBuf,
    process::{Child, Command, Stdio},
    sync::{
        atomic::{AtomicBool, Ordering},
        mpsc::{self, Receiver},
        Arc, Mutex,
    },
    time::Duration,
};
use tauri::Manager;
use tauri_plugin_dialog::DialogExt;
use tauri_plugin_opener::OpenerExt;
mod artwork;
#[cfg(any(windows, test))]
mod update_profile;

const REQUEST_TIMEOUT: Duration = Duration::from_secs(45);
const MAX_RESPONSE_BYTES: u64 = 8 * 1024 * 1024;
const MAX_PAGE_BYTES: usize = 16 * 1024 * 1024;

#[derive(Deserialize)]
struct BridgeResponse {
    id: String,
    result: Option<Value>,
    error: Option<BridgeError>,
    #[serde(rename = "binaryLength")]
    binary_length: Option<usize>,
    #[serde(skip)]
    page: Option<Vec<u8>>,
}

fn read_response(reader: &mut impl BufRead) -> Result<BridgeResponse, String> {
    let mut bytes = Vec::new();
    let count = reader
        .take(MAX_RESPONSE_BYTES + 1)
        .read_until(b'\n', &mut bytes)
        .map_err(|error| format!("Cannot read from TanaHub core: {error}"))?;
    if count == 0 {
        return Err("TanaHub core stopped unexpectedly. Try the action again.".into());
    }
    if count as u64 > MAX_RESPONSE_BYTES {
        return Err("TanaHub core returned a response larger than the supported limit.".into());
    }
    if bytes.last() != Some(&b'\n') {
        return Err("Incomplete TanaHub response header.".into());
    }
    let mut response: BridgeResponse = serde_json::from_slice(&bytes)
        .map_err(|error| format!("TanaHub core returned an invalid response: {error}"))?;
    if let Some(length) = response.binary_length {
        if !(1..=MAX_PAGE_BYTES).contains(&length) || response.error.is_some() || response.result.is_some() {
            return Err("Invalid TanaHub page header.".into());
        }
        let mut page = vec![0; length];
        reader.read_exact(&mut page).map_err(|_| "Incomplete TanaHub page.")?;
        response.page = Some(page);
    }
    Ok(response)
}

#[derive(Deserialize)]
struct BridgeError {
    message: String,
}

struct BridgeProcess {
    child: Arc<Mutex<Child>>,
    requests: mpsc::SyncSender<Vec<u8>>,
    responses: Receiver<Result<BridgeResponse, String>>,
}

impl Drop for BridgeProcess {
    fn drop(&mut self) {
        if let Ok(mut child) = self.child.lock() {
            let _ = child.kill();
            let _ = child.wait();
        }
    }
}

#[derive(Default)]
struct BridgeSession {
    process: Option<BridgeProcess>,
    sequence: u64,
}

#[derive(Default)]
struct BridgeInner {
    session: Mutex<BridgeSession>,
    // Separate from the request lock so closing the window can interrupt a pending request.
    running_child: Mutex<Option<Arc<Mutex<Child>>>>,
    closing: AtomicBool,
}

#[derive(Clone, Default)]
struct BridgeState(Arc<BridgeInner>);

#[derive(Default)]
struct AuthBridgeState(BridgeState);

#[derive(Default)]
struct ReaderBridgeState(BridgeState);

fn bridge_binary() -> Result<PathBuf, String> {
    let extension = if cfg!(windows) { ".exe" } else { "" };
    if cfg!(debug_assertions) {
        let development_binary = PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .join("binaries")
            .join(format!(
                "TanaHub.Bridge-{}{extension}",
                env!("TANAHUB_TARGET")
            ));
        if development_binary.is_file() {
            return Ok(development_binary);
        }
    }

    // Tauri bundles externalBin next to the app executable, stripping the target suffix.
    let executable = std::env::current_exe()
        .map_err(|error| format!("Cannot locate the TanaHub application: {error}"))?;
    let binary = executable
        .parent()
        .ok_or("Cannot locate the TanaHub application directory")?
        .join(format!("TanaHub.Bridge{extension}"));
    if !binary.is_file() {
        return Err("TanaHub core is missing. For development, run npm run prepare:bridge before launching the desktop app.".into());
    }
    Ok(binary)
}

impl BridgeState {
    fn spawn(&self) -> Result<BridgeProcess, String> {
        let mut command = Command::new(bridge_binary()?);
        command
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        #[cfg(windows)]
        {
            use std::os::windows::process::CommandExt;
            command.creation_flags(0x0800_0000);
        }
        let mut child = command
            .spawn()
            .map_err(|error| format!("TanaHub core could not start: {error}"))?;
        let mut stdin = child.stdin.take().ok_or("TanaHub core has no input pipe")?;
        let stdout = child
            .stdout
            .take()
            .ok_or("TanaHub core has no output pipe")?;
        let stderr = child
            .stderr
            .take()
            .ok_or("TanaHub core has no error pipe")?;
        let child = Arc::new(Mutex::new(child));
        let (sender, responses) = mpsc::sync_channel(1);
        let reader_sender = sender.clone();
        let (requests, incoming_requests) = mpsc::sync_channel::<Vec<u8>>(1);
        std::thread::spawn(move || {
            for bytes in incoming_requests {
                if let Err(error) = stdin.write_all(&bytes).and_then(|_| stdin.flush()) {
                    let _ = sender.send(Err(format!(
                        "Cannot send the request to TanaHub core: {error}"
                    )));
                    break;
                }
            }
        });
        std::thread::spawn(move || {
            let mut reader = BufReader::new(stdout);
            loop {
                let response = read_response(&mut reader);
                let failed = response.is_err();
                if reader_sender.send(response).is_err() || failed {
                    break;
                }
            }
        });
        std::thread::spawn(move || {
            // Drain diagnostics without mixing them with JSON headers or page bytes.
            for line in BufReader::new(stderr).lines().map_while(Result::ok) {
                eprintln!("[TanaHub core] {line}");
            }
        });
        *self
            .0
            .running_child
            .lock()
            .map_err(|_| "TanaHub core state is unavailable")? = Some(child.clone());
        let process = BridgeProcess {
            child,
            requests,
            responses,
        };
        if self.0.closing.load(Ordering::SeqCst) {
            return Err("TanaHub is closing".into());
        }
        Ok(process)
    }

    fn request(&self, method: String, params: Value) -> Result<tauri::ipc::Response, String> {
        if self.0.closing.load(Ordering::SeqCst) {
            return Err("TanaHub is closing".into());
        }
        if method.is_empty() || method.len() > 100 || !params.is_object() {
            return Err("Invalid TanaHub request".into());
        }
        let mut session = self
            .0
            .session
            .lock()
            .map_err(|_| "TanaHub core state is unavailable")?;
        if self.0.closing.load(Ordering::SeqCst) {
            return Err("TanaHub is closing".into());
        }
        if let Some(process) = &session.process {
            let stopped = process
                .child
                .lock()
                .map_err(|_| "TanaHub core process state is unavailable")?
                .try_wait()
                .map_err(|error| format!("Cannot check TanaHub core: {error}"))?
                .is_some();
            if stopped {
                session.process = None;
            }
        }
        if session.process.is_none() {
            session.process = Some(self.spawn()?);
        }
        session.sequence += 1;
        let id = session.sequence.to_string();
        let timeout = match method.as_str() {
            "anilist.connect" => Duration::from_secs(360),
            "anilist.sync" => Duration::from_secs(300),
            "recognition.run" => Duration::from_secs(120),
            _ => REQUEST_TIMEOUT,
        };
        let request = json!({ "id": id, "method": method, "params": params });
        let mut bytes = serde_json::to_vec(&request).map_err(|error| error.to_string())?;
        if bytes.len() > 20 * 1024 * 1024 {
            return Err("TanaHub request is too large.".into());
        }
        bytes.push(b'\n');
        let process = session
            .process
            .as_mut()
            .ok_or("TanaHub core is unavailable")?;
        if let Err(error) = process.requests.try_send(bytes) {
            session.process = None;
            return Err(format!("Cannot send the request to TanaHub core: {error}"));
        }
        let response = match process.responses.recv_timeout(timeout) {
            Ok(Ok(response)) => response,
            Ok(Err(error)) => {
                session.process = None;
                return Err(error);
            }
            Err(mpsc::RecvTimeoutError::Timeout) => {
                session.process = None;
                return Err(
                    format!("TanaHub core did not respond within {} seconds. Try the action again.", timeout.as_secs()),
                );
            }
            Err(mpsc::RecvTimeoutError::Disconnected) => {
                session.process = None;
                return Err("TanaHub core disconnected. Try the action again.".into());
            }
        };
        if response.id != id {
            session.process = None;
            return Err(
                "TanaHub core response did not match the request. Try the action again.".into(),
            );
        }
        if let Some(error) = response.error {
            return Err(error.message);
        }
        match (method.as_str(), response.page) {
            ("reading.page", Some(page)) => Ok(tauri::ipc::Response::new(page)),
            ("reading.page", None) | (_, Some(_)) => {
                session.process = None;
                Err("Invalid TanaHub page response.".into())
            }
            _ => Ok(tauri::ipc::Response::new(response.result.unwrap_or(Value::Null).to_string())),
        }
    }

    fn shutdown(&self) {
        self.0.closing.store(true, Ordering::SeqCst);
        if let Ok(running_child) = self.0.running_child.lock() {
            if let Some(child) = &*running_child {
                if let Ok(mut child) = child.lock() {
                    let _ = child.kill();
                    let _ = child.wait();
                }
            }
        }
    }
}

// The path-bearing sidecar method can only be reached from the native picker.
// The sidecar trims strings, so reject non-method characters before routing.
fn client_method(method: &str) -> bool {
    method != "reading.local"
        && method.as_bytes().first().is_some_and(u8::is_ascii_alphabetic)
        && method.bytes().all(|c| c.is_ascii_alphanumeric() || c == b'.')
}

#[tauri::command]
async fn pick_comic(
    app: tauri::AppHandle,
    reader: tauri::State<'_, ReaderBridgeState>,
) -> Result<tauri::ipc::Response, String> {
    let bridge = reader.0.clone();
    tauri::async_runtime::spawn_blocking(move || {
        let selected = app.dialog().file()
            .set_title("Open a comic")
            .add_filter("Comic book archive", &["cbz"])
            .blocking_pick_file();
        let Some(selected) = selected else {
            return Ok(tauri::ipc::Response::new("null".to_owned()));
        };
        let path = selected.into_path().map_err(|_| "Choose a local CBZ file.")?;
        if !path.is_file() || path.extension().and_then(|ext| ext.to_str())
            .is_none_or(|ext| !ext.eq_ignore_ascii_case("cbz")) {
            return Err("Choose a local CBZ file.".into());
        }
        let file = path.to_str().ok_or("Choose a CBZ with a Unicode file name.")?;
        bridge.request("reading.local".into(), json!({ "path": file }))
    }).await.map_err(|_| "Could not open the comic picker.")?
}

#[tauri::command]
async fn backend_request(
    state: tauri::State<'_, BridgeState>,
    auth: tauri::State<'_, AuthBridgeState>,
    reader: tauri::State<'_, ReaderBridgeState>,
    method: String,
    params: Value,
) -> Result<tauri::ipc::Response, String> {
    if !client_method(&method) {
        return Err("Unsupported TanaHub request.".into());
    }
    // Keep slow reading servers and OAuth independent of library actions.
    let bridge = if method == "anilist.connect" {
        auth.0.clone()
    } else if method.starts_with("reading.") || method == "media.watch" {
        reader.0.clone()
    } else {
        state.inner().clone()
    };
    tauri::async_runtime::spawn_blocking(move || bridge.request(method, params))
        .await
        .map_err(|error| format!("TanaHub core request failed: {error}"))?
}

#[tauri::command]
async fn save_export(app: tauri::AppHandle, text: String, file_name: String, format: String) -> Result<bool, String> {
    if text.len() > 8 * 1024 * 1024 || !matches!(format.as_str(), "csv" | "xml") {
        return Err("Unsupported library export.".into());
    }
    if file_name.is_empty() || file_name.len() > 100 || file_name.contains(['/', '\\']) {
        return Err("Invalid export name.".into());
    }
    tauri::async_runtime::spawn_blocking(move || {
        let selected = app.dialog().file().set_title("Export your library")
            .set_file_name(file_name).add_filter("Library export", &[format.as_str()]).blocking_save_file();
        let Some(selected) = selected else { return Ok(false); };
        let path = selected.into_path().map_err(|_| "Choose a local file to save the export.")?;
        std::fs::write(path, text).map_err(|_| "Could not save the export. Choose another location.")?;
        Ok(true)
    }).await.map_err(|_| "Could not open the save dialog.")?
}

#[tauri::command]
fn open_external(app: tauri::AppHandle, url: String) -> Result<(), String> {
    let parsed = tauri::Url::parse(&url).map_err(|_| "Invalid link.")?;
    if !matches!(parsed.scheme(), "https" | "http") || parsed.host_str().is_none()
        || !parsed.username().is_empty() || parsed.password().is_some() || url.len() > 4096 {
        return Err("This link cannot be opened.".into());
    }
    app.opener().open_url(parsed.as_str(), None::<&str>).map_err(|_| "Could not open the browser.".into())
}

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    #[cfg(windows)]
    if let Some(directory) = update_profile::restart_directory(std::env::args_os().skip(1)) {
        // Set this before Tauri starts threads, builds the artwork cache or
        // launches any of the library, authentication and reader processes.
        std::env::set_var("TANAHUB_DATA_DIRECTORY", directory);
    }

    let app = tauri::Builder::default()
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_clipboard_manager::init())
        .plugin(tauri_plugin_opener::init())
        .plugin(tauri_plugin_updater::Builder::new().build())
        .plugin(tauri_plugin_process::init())
        .manage(BridgeState::default())
        .manage(AuthBridgeState::default())
        .manage(ReaderBridgeState::default())
        .setup(|app| {
            let root = std::env::var_os("TANAHUB_DATA_DIRECTORY")
                .map(PathBuf::from).filter(|path| path.is_absolute())
                .map(|path| path.join("artwork-cache"))
                .or_else(|| app.path().app_cache_dir().ok().map(|path| path.join("artwork")));
            let root = root.filter(|path| std::fs::create_dir_all(path).is_ok()
                && app.asset_protocol_scope().allow_directory(path, true).is_ok());
            app.manage(artwork::ArtworkCache::new(root));
            Ok(())
        })
        .invoke_handler(tauri::generate_handler![backend_request, pick_comic, save_export, open_external, cache_artwork, update_support, prepare_update, resume_after_update])
        .build(tauri::generate_context!())
        .expect("Could not initialize the TanaHub desktop window");
    app.run(|handle, event| {
        if matches!(
            event,
            tauri::RunEvent::Exit | tauri::RunEvent::ExitRequested { .. }
        ) {
            handle.state::<BridgeState>().shutdown();
            handle.state::<AuthBridgeState>().0.shutdown();
            handle.state::<ReaderBridgeState>().0.shutdown();
        }
    });
}

#[tauri::command]
async fn cache_artwork(cache: tauri::State<'_, artwork::ArtworkCache>, url: String) -> Result<Option<String>, String> {
    cache.resolve(&url).await
}

#[tauri::command]
fn update_support() -> Value {
    if cfg!(debug_assertions) {
        json!({"supported": false, "reason": "In-app installation is available in packaged desktop builds. Run a release package or use Browse releases."})
    } else if cfg!(target_os = "linux") && std::env::var_os("APPIMAGE").is_none() {
        json!({"supported": false, "reason": "In-app updates on Linux require the AppImage. Update the DEB version through your package manager or Browse releases."})
    } else {
        json!({"supported": true, "reason": null})
    }
}

#[tauri::command]
async fn prepare_update(state: tauri::State<'_, BridgeState>, auth: tauri::State<'_, AuthBridgeState>, reader: tauri::State<'_, ReaderBridgeState>) -> Result<(), String> {
    let state = state.inner().clone();
    let auth = auth.0.clone();
    let reader = reader.0.clone();
    tauri::async_runtime::spawn_blocking(move || {
        pause_for_update(&state, &auth, &reader)
    }).await.map_err(|_| "Could not prepare the application for updating.")?
}

#[tauri::command]
fn resume_after_update(state: tauri::State<'_, BridgeState>, auth: tauri::State<'_, AuthBridgeState>, reader: tauri::State<'_, ReaderBridgeState>) {
    state.0.closing.store(false, Ordering::SeqCst);
    auth.0.0.closing.store(false, Ordering::SeqCst);
    reader.0.0.closing.store(false, Ordering::SeqCst);
}

fn pause_for_update(state: &BridgeState, auth: &BridgeState, reader: &BridgeState) -> Result<(), String> {
    // Never replace a running sidecar or interrupt an in-flight save/import/OAuth request.
    let mut normal = state.0.session.try_lock().map_err(|_| "Finish the current library operation, then try again.")?;
    let mut authentication = auth.0.session.try_lock().map_err(|_| "Finish connecting AniList, then try again.")?;
    let mut reading = reader.0.session.try_lock().map_err(|_| "Finish the reading request, then try again.")?;
    state.0.closing.store(true, Ordering::SeqCst);
    auth.0.closing.store(true, Ordering::SeqCst);
    reader.0.closing.store(true, Ordering::SeqCst);
    reading.process = None;
    normal.process = None;
    authentication.process = None;
    state.0.running_child.lock().map_err(|_| "Could not release the core.")?.take();
    reader.0.running_child.lock().map_err(|_| "Could not release the reader.")?.take();
    auth.0.running_child.lock().map_err(|_| "Could not release authentication.")?.take();
    Ok(())
}

#[cfg(test)]
mod reader_tests {
    use super::*;

    #[test]
    fn file_paths_are_reserved_for_native_picker() {
        assert!(client_method("reading.open"));
        assert!(client_method("library.progress.set"));
        assert!(!client_method("reading.local"));
        assert!(!client_method(" reading.local"));
        assert!(!client_method("reading.local\u{00a0}"));
    }
}

#[cfg(test)]
mod update_tests {
    use super::*;
    #[test]
    fn updating_waits_for_existing_library_and_authentication_operations() {
        let state = BridgeState::default();
        let auth = BridgeState::default();
        let reader = BridgeState::default();
        let library_request = state.0.session.lock().unwrap();
        assert!(pause_for_update(&state, &auth, &reader).is_err());
        assert!(!state.0.closing.load(Ordering::SeqCst));
        drop(library_request);
        let authentication = auth.0.session.lock().unwrap();
        assert!(pause_for_update(&state, &auth, &reader).is_err());
        assert!(!state.0.closing.load(Ordering::SeqCst));
        drop(authentication);
        let page = reader.0.session.lock().unwrap();
        assert!(pause_for_update(&state, &auth, &reader).is_err());
        assert!(!state.0.closing.load(Ordering::SeqCst));
        drop(page);
        assert!(pause_for_update(&state, &auth, &reader).is_ok());
        assert!(state.0.closing.load(Ordering::SeqCst));
        assert!(auth.0.closing.load(Ordering::SeqCst));
        assert!(reader.0.closing.load(Ordering::SeqCst));
    }

    #[test]
    fn page_bytes_are_bounded_and_do_not_consume_the_next_json_line() {
        let mut stream = &b"{\"id\":\"1\",\"binaryLength\":4}\n\0\xff\nx{\"id\":\"2\",\"result\":7}\n"[..];
        assert_eq!(read_response(&mut stream).unwrap().page.unwrap(), b"\0\xff\nx");
        assert_eq!(read_response(&mut stream).unwrap().result, Some(json!(7)));
        for len in [0, MAX_PAGE_BYTES + 1, 4] {
            let frame = format!("{}\n", json!({"id":"1","binaryLength":len}));
            assert!(read_response(&mut frame.as_bytes()).is_err());
        }
        let incomplete = json!({"id":"1","result":0}).to_string();
        assert!(read_response(&mut incomplete.as_bytes()).is_err());
        let mixed = format!("{}\nx", json!({"id":"1","result":7,"binaryLength":1}));
        assert!(read_response(&mut mixed.as_bytes()).is_err());
    }
}
