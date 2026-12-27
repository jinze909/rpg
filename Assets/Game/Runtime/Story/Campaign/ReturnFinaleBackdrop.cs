using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>Where a chapter of the third act plays (ReturnFinaleBackdrop).</summary>
    public enum ReturnFinalePlace
    {
        None = 0,
        /// <summary>The boat in the fog: the crossing to Huilan and the cove outside the pass (M11, M14 landing).</summary>
        Sea = 1,
        /// <summary>Lu Jun alone, his guard stood down (M12 under the bell tower).</summary>
        LuJunAlone = 2,
        /// <summary>The Linchao quay at dusk (M13, the evening before departure).</summary>
        QuayDusk = 3,
        /// <summary>Lu Jun's ranks drawn up by day (M14, route A).</summary>
        SquareDay = 4,
        /// <summary>The same ranks at night (M14, routes B and C).</summary>
        SquareNight = 5,
        /// <summary>The quay by day (coming home before M15, and M16's afternoon).</summary>
        QuayDay = 6,
        /// <summary>The next memorial day, before the stele with the crowd out (M15).</summary>
        SteleFestival = 7,
        /// <summary>The quay by lantern light (the small banquet after M15).</summary>
        QuayNight = 8
    }

    /// <summary>
    /// The place behind the story panels of M11 to M16. Those chapters are
    /// read in a panel along the bottom of the screen; before this the rest
    /// of the screen was black. It holds an existing world (the Linchao town
    /// or Lu Jun's camp) still behind the panel, as the M08 workshop does, or
    /// shows the ship on the fog sea.
    ///
    /// Presentation only: it takes no input, reads no facts and saves
    /// nothing. The owner (M06MineCampSceneHost) says where the open chapter
    /// plays. Lu Jun's camp stands in for Huilan Pass until the pass has its
    /// own map (PLACEHOLDER / ART_REVIEW_REQUIRED).
    /// </summary>
    public sealed class ReturnFinaleBackdrop : IDisposable
    {
        public const string TownName = "Finale Linchao backdrop";
        public const string CampName = "Finale Huilan backdrop";
        public const string SeaName = "Finale sea backdrop";
        // Below every chapter panel (140 and up) and the held worlds' own canvas.
        private const int SeaSortingOrder = 90;
        private const float SeaFogDensity = 0.45f;

        private readonly Transform parent;
        private LinchaoTownWalk town;
        private OldGuardCampWalk camp;
        private Canvas seaCanvas;
        private float seaAspect, seaPanelTop;
        private bool disposed;

        public ReturnFinalePlace Place { get; private set; }
        public LinchaoSquareWorld Town => town != null ? town.World : null;
        /// <summary>The held town itself, for a scene that walks on from its panel (M15DocksideWalk).</summary>
        public LinchaoTownWalk HeldTown => town != null && town.IsHolding ? town : null;
        public OldGuardCampWorld Camp => camp != null ? camp.World : null;
        public FogSeaStage Sea { get; private set; }

        public ReturnFinaleBackdrop(Transform parent)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
        }

        /// <summary>
        /// Show a place, or None to give the screen back. A place whose
        /// world cannot be built stays empty: the chapter is still readable.
        /// </summary>
        public void Show(ReturnFinalePlace place)
        {
            if (disposed || place == Place)
                return;
            Place = place;
            // The panel in front is already open: building a world behind it
            // must not take the highlighted option away.
            GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            try
            {
                switch (place)
                {
                    case ReturnFinalePlace.Sea:
                        ReleaseTown();
                        ReleaseCamp();
                        ShowSea();
                        break;
                    case ReturnFinalePlace.LuJunAlone:
                        ShowCamp(false, OldGuardCampLight.Dusk);
                        break;
                    case ReturnFinalePlace.SquareDay:
                        ShowCamp(true, OldGuardCampLight.Day);
                        break;
                    case ReturnFinalePlace.SquareNight:
                        ShowCamp(true, OldGuardCampLight.Night);
                        break;
                    case ReturnFinalePlace.QuayDusk:
                        ShowTown(M08LinchaoNightTown.QuayStepsMarker, LinchaoTimeOfDay.Dusk, festival: false);
                        break;
                    case ReturnFinalePlace.QuayDay:
                        ShowTown(M08LinchaoNightTown.QuayStepsMarker, LinchaoTimeOfDay.Day, festival: false);
                        break;
                    case ReturnFinalePlace.QuayNight:
                        ShowTown(M08LinchaoNightTown.QuayStepsMarker, LinchaoTimeOfDay.Night, festival: false);
                        break;
                    case ReturnFinalePlace.SteleFestival:
                        ShowTown("stele_front", LinchaoTimeOfDay.Day, festival: true);
                        break;
                    default:
                        ReleaseAll();
                        break;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("Finale backdrop " + place + " unavailable: " + error);
                ReleaseAll();
                RpgInputAdapter.SetUiContext();
            }
            if (focused != null && EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject != focused)
                EventSystem.current.SetSelectedGameObject(focused);
        }

        /// <summary>Keep the ship above the open panel (its top edge above the canvas bottom).</summary>
        public void LayoutSea(float aspect, float panelTop)
        {
            if (Sea == null || Sea.Root == null ||
                (Mathf.Approximately(aspect, seaAspect) && Mathf.Approximately(panelTop, seaPanelTop)))
                return;
            seaAspect = aspect;
            seaPanelTop = panelTop;
            M07ExtractionNightView.ComputeVoyageSeaFrame(aspect, panelTop, out Vector2 center, out float scale);
            RectTransform root = Sea.Root;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.localScale = new Vector3(scale, scale, 1f);
            root.anchoredPosition = center;
        }

        private void ShowTown(string marker, LinchaoTimeOfDay time, bool festival)
        {
            ReleaseCamp();
            ReleaseSea();
            // The town is large: moving on between two of its places keeps it.
            if (town == null || town.World == null || town.World.IsDisposed)
            {
                ReleaseTown();
                town = LinchaoTownWalk.BeginAtSpots(parent, TownName, marker, Vector2Int.zero,
                    string.Empty, string.Empty);
                if (town == null || !town.HoldHere())
                {
                    ReleaseTown();
                    RpgInputAdapter.SetUiContext();
                    return;
                }
            }
            LinchaoSquareWorld world = town.World;
            if (world.Map.TryGetMarker(marker, out Vector2Int cell))
                town.PlaceAtCell(cell + (marker == M08LinchaoNightTown.QuayStepsMarker
                    ? M08LinchaoNightTown.SpawnOffset : Vector2Int.zero));
            if (marker == "stele_front" && world.Map.TryGetMarker("stele", out Vector2Int stele))
                town.FaceToward(stele);
            world.SetFestivalOver(!festival);
            world.SetTimeOfDay(time);
            world.CutCameraToFocus();
        }

        private void ShowCamp(bool ranks, OldGuardCampLight light)
        {
            ReleaseTown();
            ReleaseSea();
            if (camp == null || camp.World == null || camp.World.IsDisposed)
            {
                ReleaseCamp();
                camp = OldGuardCampWalk.BeginHeldAtRollCall(parent, CampName);
                if (camp == null)
                {
                    RpgInputAdapter.SetUiContext();
                    return;
                }
            }
            camp.World.SetRanksOut(ranks);
            camp.World.SetLight(light);
        }

        private void ShowSea()
        {
            seaCanvas = RpgUiTheme.CreateScreenCanvas(parent, SeaName, SeaSortingOrder);
            var backing = RpgUiTheme.CreatePanel(seaCanvas.transform, "Sea backing",
                Vector2.zero, FogSeaCardBackdrop.BackingColor);
            backing.raycastTarget = false;
            RectTransform rect = backing.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            Sea = new FogSeaStage(rect, RpgPixelArtManifest.LoadDefault());
            Sea.ShowAmbient(SeaFogDensity);
            seaAspect = seaPanelTop = -1f;
        }

        private void ReleaseTown()
        {
            LinchaoTownWalk held = town;
            town = null;
            if (!ReferenceEquals(held, null))
                held.Release();
        }

        private void ReleaseCamp()
        {
            OldGuardCampWalk held = camp;
            camp = null;
            if (!ReferenceEquals(held, null))
                held.Release();
        }

        private void ReleaseSea()
        {
            Sea = null;
            if (seaCanvas != null)
                RpgUiTheme.SafeDestroyCanvas(seaCanvas.gameObject);
            seaCanvas = null;
        }

        private void ReleaseAll()
        {
            ReleaseTown();
            ReleaseCamp();
            ReleaseSea();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Place = ReturnFinalePlace.None;
            ReleaseAll();
        }
    }
}
