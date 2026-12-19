use std::{ffi::OsString, path::PathBuf};

// Paired with windows/installer-hooks.nsh. Only the restarted process and
// its children receive the override. Normal shortcuts keep using their own
// environment.
pub(super) fn restart_directory(mut args: impl Iterator<Item = OsString>) -> Option<PathBuf> {
    args.find(|arg| arg == "--tanahub-update-profile")?;
    let value = args.next()?.into_string().ok()?;
    let directory = PathBuf::from(value.strip_suffix(r"\.")?);
    directory.is_absolute().then_some(directory)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn parse(args: &[&str]) -> Option<PathBuf> {
        restart_directory(args.iter().map(OsString::from))
    }

    #[test]
    fn preserves_unicode_spaces_and_trailing_separators() {
        let root = std::env::temp_dir().join("Моя библиотека & 01");
        for suffix in ["", std::path::MAIN_SEPARATOR_STR] {
            let directory = format!("{}{suffix}", root.display());
            let value = format!(r"{directory}\.");
            let parsed = parse(&["--other", "--tanahub-update-profile", &value]).unwrap();
            assert_eq!(parsed.as_os_str(), directory.as_str());
        }
    }

    #[test]
    fn ignores_ordinary_launches_and_incomplete_or_relative_paths() {
        assert_eq!(parse(&[]), None);
        assert_eq!(parse(&["--other", r"folder\."]), None);
        assert_eq!(parse(&["--tanahub-update-profile"]), None);
        assert_eq!(parse(&["--tanahub-update-profile", r"..\folder\."]), None);
        let absolute = std::env::temp_dir();
        assert_eq!(
            parse(&["--tanahub-update-profile", absolute.to_str().unwrap()]),
            None
        );
    }
}
