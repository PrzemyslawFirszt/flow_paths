(setq *hatch_layer* "FP_GREEN")
(setq *block_prefix* "PDV_INS")

(defun c:fp (/ ent obj colour)

  (while
    (setq ent (car (entsel "\nSelect instrument: ")))

    (setq obj (vlax-ename->vla-object ent))

    (setq colour (car (FP_GET_COLOUR)))

    (create_block_extents_hatch
      obj
      colour
      "SOLID"
      1.0)
  )

  (princ)
)

(defun fp_apply_style (obj)

  (cond

    ((= (fp_get_mode)
        "FULL_HATCH")

(setq colour (car (FP_GET_COLOUR)))

(create_block_extents_hatch
    obj
    colour
    "SOLID"
    1.0)

    ;; more modes later

  )
)


(defun create_block_extents_hatch
       (vla_block hatch_layer hatch_pattern hatch_scale /
        doc ms min_pt max_pt
        x1 y1 x2 y2
        pline pts hatch sa layers)

  (setq doc    (vla-get-activedocument (vlax-get-acad-object))
        ms     (vla-get-modelspace doc)
        layers (vla-get-layers doc))

  ;; Create hatch layer if needed
  (if (not (tblsearch "LAYER" hatch_layer))
    (vla-add layers hatch_layer))

  ;; Get block extents
(setq extents (get_block_geometry_extents vla_block)
      min_pt (car extents)
      max_pt (cadr extents))

(setq ins_pt (vlax-get vla_block 'InsertionPoint))

(setq min_pt
      (mapcar '+ min_pt ins_pt))

(setq max_pt
      (mapcar '+ max_pt ins_pt))

(setq x1 (car min_pt)
      y1 (cadr min_pt)
      x2 (car max_pt))

;; Force square using X dimension
(setq y2 (+ y1 (- x2 x1)))

  ;; Rectangle boundary
  (setq pts
    (vlax-make-safearray vlax-vbdouble '(0 . 9)))

  (vlax-safearray-fill pts
    (list
      x1 y1
      x2 y1
      x2 y2
      x1 y2
      x1 y1))

  (setq pline
    (vla-addlightweightpolyline ms pts))

  (vla-put-closed pline :vlax-true)

  ;; Create hatch
  (setq hatch
    (vla-addhatch
      ms
      acHatchPatternTypePreDefined
      hatch_pattern
      :vlax-true))

  ;; Explicit hatch layer
  (vla-put-layer hatch hatch_layer)

  (vla-put-patternscale hatch hatch_scale)

  ;; Associate boundary
  (setq sa
    (vlax-make-safearray
      vlax-vbobject
      '(0 . 0)))

  (vlax-safearray-put-element sa 0 pline)

  (vla-appendouterloop hatch sa)
  (vla-evaluate hatch)

  ;; Remove boundary if desired
  (vla-delete pline)

  hatch
)

(defun get_block_geometry_extents (blkref / blk minpt maxpt obj objmin objmax)

  (setq blk (vla-item
              (vla-get-blocks
                (vla-get-activedocument (vlax-get-acad-object)))
              (vla-get-effectivename blkref)))

  (vlax-for obj blk
    (if (not (member (vla-get-objectname obj)
                     '("AcDbAttributeDefinition"
                       "AcDbAttribute")))
      (progn
        (vla-getboundingbox obj 'objmin 'objmax)

        (setq objmin (vlax-safearray->list objmin)
              objmax (vlax-safearray->list objmax))

        (if minpt
          (progn
            (setq minpt (mapcar 'min minpt objmin))
            (setq maxpt (mapcar 'max maxpt objmax)))
          (setq minpt objmin
                maxpt objmax)))))
  (list minpt maxpt)
)

(defun fp_show_dialog (/ dcl_id result)

  (setq dcl_id (load_dialog "flow_path.dcl"))

  (if (not (new_dialog "flow_path" dcl_id))
    (exit))

  (action_tile "green"
    "(setq *hatch_layer* \"FP_GREEN\")")

  (action_tile "orange"
    "(setq *hatch_layer* \"FP_ORANGE\")")

  (setq result (start_dialog))

  (unload_dialog dcl_id)

  result
)


(defun fp_com ()
  (vlax-get-or-create-object "FlowPath.Settings")
)



