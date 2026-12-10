(defun c:fpc (/ *error* old_lwdisplay ent obj new_obj)
  (setq layer_name "FP_LINES_CONT")
  (setq layer_colour "0,0,255")
  (setq layer_transparency "60")
  (setq layer_line_width "1.5")
  
  (vl-load-com)
  
  ;; Save current setting
  (setq old_lwdisplay (getvar "LWDISPLAY"))

  ;; Error/ESC handler
  (defun *error* (msg)
    (setvar "LWDISPLAY" old_lwdisplay)
    (if (and msg (/= msg "Function cancelled"))
      (princ (strcat "\nError: " msg))
    )
    (princ)
  )

  ;; Enable lineweight display
  (setvar "LWDISPLAY" 1)

  ;; Create/update layer
  (command
    "_.-LAYER"
    "_M"  layer_name
     "_C"  "_T" layer_colour layer_name
    "_TR"  layer_transparency layer_name
    "_LW" layer_line_width layer_name
    ""
  )

  (prompt "\nSelect object to copy. ESC to finish.")

  (while T
    	(setq ent (car (entsel "\nSelect object: ")))

    	(setq obj     (vlax-ename->vla-object ent)
        	  new_obj (vla-copy obj))

    	(vla-put-Layer new_obj layer_name)
  )

  ;; Normally unreachable because ESC exits via *error*,
  ;; but included for completeness.
  (setvar "LWDISPLAY" old_lwdisplay)
  (princ)
)
