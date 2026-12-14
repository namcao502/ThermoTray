use crate::hardware::{HardwareReadings, SensorReader};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::thread::JoinHandle;
use std::time::{Duration, Instant};

const READ_INTERVAL: Duration = Duration::from_secs(1);
const STOP_POLL: Duration = Duration::from_millis(50);

/// Owns the only `SensorReader`, so reads never race and need no lock like the C# `_sensorLock`.
pub struct SensorThread {
    handle: JoinHandle<()>,
    stop: Arc<AtomicBool>,
    latest: Arc<Mutex<HardwareReadings>>,
}

impl SensorThread {
    pub fn start(reader: SensorReader, on_readings: impl Fn(HardwareReadings) + Send + 'static) -> SensorThread {
        let stop = Arc::new(AtomicBool::new(false));
        let latest = Arc::new(Mutex::new(HardwareReadings::default()));
        let handle = {
            let stop = Arc::clone(&stop);
            let latest = Arc::clone(&latest);
            std::thread::Builder::new()
                .name("sensor".into())
                .spawn(move || run(reader, &stop, &latest, on_readings))
                .expect("failed to spawn sensor thread")
        };
        SensorThread { handle, stop, latest }
    }

    pub fn latest(&self) -> HardwareReadings {
        self.latest.lock().unwrap_or_else(|e| e.into_inner()).clone()
    }

    /// Sets the flag and joins; the reader (PawnIO handle) is dropped on its own thread.
    pub fn stop(self) {
        self.stop.store(true, Ordering::SeqCst);
        if self.handle.join().is_err() {
            crate::common::logger::error("Sensor thread panicked.");
        }
    }
}

fn run(
    mut reader: SensorReader,
    stop: &AtomicBool,
    latest: &Mutex<HardwareReadings>,
    on_readings: impl Fn(HardwareReadings),
) {
    while !stop.load(Ordering::SeqCst) {
        let started = Instant::now();
        let readings = reader.read();
        *latest.lock().unwrap_or_else(|e| e.into_inner()) = readings.clone();
        on_readings(readings);
        // Short sleeps keep Exit responsive instead of waiting out a full interval.
        while !stop.load(Ordering::SeqCst) && started.elapsed() < READ_INTERVAL {
            std::thread::sleep(STOP_POLL);
        }
    }
}
