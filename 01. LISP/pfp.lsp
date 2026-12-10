(defun c:pfp (/ old_trans)
  (setq root_dir "C:\\DSG\\PDFS\\")
  (setq pdf_file_name (strcat root_dir (substr (getvar 'dwgname) 1 (- (strlen (getvar 'dwgname)) 4)) ".pdf"))

  (setq old_trans (getvar "PLOTTRANSPARENCYOVERRIDE"))

  (setvar "PLOTTRANSPARENCYOVERRIDE" 2)

  (if (= 0 (getvar "TILEMODE"))
    (command "-plot"		; plot command for Paper space
	     	"Y"		; detailed plot configuration Yes/No
  		""		; layout name - use default
		"DWG To PDF.pc3"	; output device name
		"ISO full bleed A4 (210.00 x 297.00 MM)"		; paper size
		"M"		; paper unit Inches/Milimetes
		"L"		; drawing orientation Portrait/Landscape
		"Y"		; plot upside down Yes/No
		"E"		; plot area Display/Extents/Limits/View/Window
		"F"		; plot scale Fit
		"C"		; plot offset Center
		"Y"		; plot with plot styles Yes/No
		"monochrome.ctb"; plot style table name monochrome.ctb
	     	"Y"		; plot with lineweights Yes/No
	     	"Y"		; scale lineweights Yes/No
		"Y"		; Plot paper space first
		"N"		; Hide paperspace objects?
	     	pdf_file_name 		; File name		
		"N"		; save changes to page setup Yes/No
		"Y"		; proceed with plot Yes/No
	    )
    
    (command "-plot"		; plot command for Model space
	     	"Y"		; detailed plot configuration Yes/No
  		""		; layout name - use default
		"DWG To PDF.pc3"	; output device name
		"ISO full bleed A4 (210.00 x 297.00 MM)"		; paper size
		"M"		; paper unit Inches/Milimetes
		"L"		; drawing orientation Portrait/Landscape
		"Y"		; plot upside down Yes/No
		"E"		; plot area Display/Extents/Limits/View/Window
		"F"		; plot scale Fit
		"C"		; plot offset Center
		"Y"		; plot with plot styles Yes/No
		"monochrome.ctb"; plot style table name monochrome.ctb
	     	"Y"		; plot with lineweights Yes/No
		"A"		; shade plot setting As displayed
		pdf_file_name ; File name
		"N"		; save changes to page setup Yes/No
		"Y"		; proceed with plot Yes/No
	    )
  )

  (setvar "PLOTTRANSPARENCYOVERRIDE" old_trans)

  (princ)
)
