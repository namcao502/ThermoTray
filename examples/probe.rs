use std::thread::sleep;
use std::time::Duration;
use thermotray::hardware::SensorReader;

fn main() {
    let mut reader = SensorReader::open();
    for _ in 0..5 {
        sleep(Duration::from_secs(1));
        println!("{:?}", reader.read());
    }
}
