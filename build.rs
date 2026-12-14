fn main() {
    let version = std::env::var("CARGO_PKG_VERSION").unwrap_or_else(|_| "0.0.0".into());
    let mut parts = version.split('.').map(|p| p.parse::<u32>().unwrap_or(0));
    let (major, minor, patch) = (
        parts.next().unwrap_or(0),
        parts.next().unwrap_or(0),
        parts.next().unwrap_or(0),
    );
    println!("cargo:rerun-if-changed=resources/app.rc");
    println!("cargo:rerun-if-changed=app.manifest");
    println!("cargo:rerun-if-changed=app.ico");
    slint_build::compile("ui/app.slint").unwrap();
    embed_resource::compile(
        "resources/app.rc",
        [
            format!("VER_MAJOR={major}"),
            format!("VER_MINOR={minor}"),
            format!("VER_PATCH={patch}"),
            format!("VER_STRING=\"{version}\""),
        ],
    )
    .manifest_required()
    .unwrap();
}

