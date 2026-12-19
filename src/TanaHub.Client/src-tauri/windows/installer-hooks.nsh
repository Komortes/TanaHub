; RunAsUser can rebuild the environment from the Windows account. Forward
; just the profile directory in Tauri's existing /R /ARGS restart instead.
!macro NSIS_HOOK_POSTINSTALL
  StrCmp $UpdateMode 1 0 profile_done
  ${GetOptions} $CMDLINE "/R" $0
  IfErrors profile_done
  ${GetOptions} $CMDLINE "/ARGS" $0
  IfErrors profile_done

  ; Subsequent updates already carry the arguments of the running client.
  ${StrLoc} $1 $0 "--tanahub-update-profile " ">"
  StrCmp $1 "" 0 profile_done
  System::Call 'kernel32::GetEnvironmentVariableW(w "TANAHUB_DATA_DIRECTORY", w .r0, i ${NSIS_MAX_STRLEN}) i .r1'
  StrCmp $1 0 profile_done

  ; The final \. keeps a trailing backslash from escaping the closing quote.
  ${StrLoc} $2 $0 '"' ">"
  StrCpy $3 '$CMDLINE --tanahub-update-profile "$0\."'
  StrCpy $4 $3 3 -3
  ${If} $1 >= ${NSIS_MAX_STRLEN}
  ${OrIf} $2 != ""
  ${OrIf} $4 != '\."'
    ; Never start the wrong profile if the argument would be truncated.
    StrCpy $CMDLINE ""
    MessageBox MB_OK|MB_ICONEXCLAMATION "Update installed. Reopen TanaHub with your original data directory." /SD IDOK
  ${Else}
    StrCpy $CMDLINE $3
  ${EndIf}
  profile_done:
!macroend
