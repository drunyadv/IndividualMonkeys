using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace OopsAllMonkeys.Adaptive.Tests
{
    public class TestSceneBindingsTests
    {
        [Test] public void CabinFeedbackIsBoundToTheEquipmentThatDisplaysIt()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Test.unity");
            try
            {
                var parts = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                var circuit = new SerializedObject(parts.OfType<LightingCircuit>().Single());
                var stand = parts.OfType<Searchlight>().Single();
                var beacon = (GameObject)circuit.FindProperty("beaconLens").objectReferenceValue;
                var aisle = (GameObject)circuit.FindProperty("aisleStrips").objectReferenceValue;
                Assert.IsTrue(beacon.transform.IsChildOf(stand.transform));
                Assert.IsFalse(aisle.transform.IsChildOf(stand.transform));
                var trigger = (Transform)new SerializedObject(stand).FindProperty("trigger").objectReferenceValue;
                var useKey = (GameObject)new SerializedObject(stand.GetComponent<ServicePanel>())
                    .FindProperty("keyCap").objectReferenceValue;
                Assert.IsTrue(useKey.transform.IsChildOf(trigger));

                var cargo = parts.OfType<FragileCargo>().Single();
                var bindings = new SerializedObject(cargo);
                var lid = (Transform)bindings.FindProperty("lid").objectReferenceValue;
                var repair = (GameObject)bindings.FindProperty("repairMark").objectReferenceValue;
                Assert.IsTrue(repair.transform.IsChildOf(cargo.transform));
                Assert.IsFalse(repair.transform.IsChildOf(lid));
                foreach (var prompt in new[] { "pickupMark", "carryMark", "repairMark" })
                    Assert.IsFalse(((GameObject)bindings.FindProperty(prompt).objectReferenceValue).activeSelf);

                var terminal = parts.OfType<CalibrationTerminal>().Single();
                var camera = (Camera)new SerializedObject(terminal).FindProperty("operatorCamera").objectReferenceValue;
                camera.aspect = 16f / 9f;
                foreach (var target in new[] { terminal.transform, trigger, cargo.transform })
                {
                    var point = camera.WorldToViewportPoint(target.position);
                    Assert.Greater(point.z, 0, target.name);
                    Assert.That(point.x, Is.InRange(.05f, .95f), target.name);
                    Assert.That(point.y, Is.InRange(.05f, .95f), target.name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test] public void TerminalUsesCabinCameraAndAWorldSurfaceWithRoomAroundIt()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Test.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var terminal = roots.SelectMany(root => root.GetComponentsInChildren<CalibrationTerminal>(true)).Single();
                var bindings = new SerializedObject(terminal);
                var camera = (Camera)bindings.FindProperty("operatorCamera").objectReferenceValue;
                var pose = (Transform)bindings.FindProperty("viewingPose").objectReferenceValue;
                var volume = (GameObject)bindings.FindProperty("focusVolume").objectReferenceValue;
                var display = (UIDocument)bindings.FindProperty("document").objectReferenceValue;
                var backlight = (MeshRenderer)bindings.FindProperty("displayBacklight").objectReferenceValue;
                Assert.AreSame(display.transform, backlight.transform.parent);
                Assert.IsFalse(backlight.enabled);
                Assert.IsNull(backlight.GetComponent<Collider>(), "The backlight must allow clicks to reach the display.");
                Assert.IsTrue(backlight.sharedMaterial.HasProperty("_Gain"));
                Assert.AreSame(roots.SelectMany(root => root.GetComponentsInChildren<Camera>(true)).Single(), camera);
                Assert.IsFalse(volume.activeSelf);
                var profile = volume.GetComponent<UnityEngine.Rendering.Volume>().sharedProfile;
                Assert.IsTrue(profile.TryGet<UnityEngine.Rendering.Universal.DepthOfField>(out var focus) && focus.active);
                Assert.IsFalse(profile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var color)
                    && color.active && color.postExposure.overrideState, "Opening the terminal must preserve cabin exposure.");
                Assert.AreEqual(PanelRenderMode.WorldSpace, display.panelSettings.renderMode);
                float distance = Vector3.Dot(display.transform.position - pose.position, pose.forward);
                float visibleHeight = 2 * distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2);
                const float layoutPointsPerWorldUnit = 100f;
                float panelHeight = display.worldSpaceSize.y * display.transform.lossyScale.y / layoutPointsPerWorldUnit;
                Assert.That(panelHeight / visibleHeight, Is.InRange(.5f, .95f));
                var focusCollider = volume.GetComponent<Collider>();
                Assert.IsTrue(focusCollider.isTrigger);
                Assert.Less(Vector3.Distance(pose.position, focusCollider.transform.position), .01f);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test] public void TestHasOneFirstPersonRigWithBothArmsBound()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Test.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var player = roots.Single(o => o.name == "Test Player");
                var camera = roots.SelectMany(o => o.GetComponentsInChildren<Camera>(true)).Single();
                Assert.AreSame(player.transform.Find("Camera Pivot/CameraPos"), camera.transform.parent);
                Assert.AreEqual(Vector3.zero, camera.transform.localPosition);
                var animator = player.GetComponentInChildren<Animator>();
                Assert.IsTrue(animator.isHuman);
                Assert.IsNotNull(animator.runtimeAnimatorController);
                var arms = player.GetComponentsInChildren<MonoBehaviour>()
                    .Where(c => c.GetType().Name == "TwoBoneIKConstraint").ToArray();
                Assert.AreEqual(2, arms.Length);
                foreach (var arm in arms)
                {
                    var data = new SerializedObject(arm);
                    foreach (string bone in new[] { "m_Root", "m_Mid", "m_Tip", "m_Target", "m_Hint" })
                        Assert.IsNotNull(data.FindProperty("m_Data." + bone).objectReferenceValue, arm.name + " " + bone);
                }
                var objects = roots.SelectMany(o => o.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                var terminal = objects.OfType<CalibrationTerminal>().Single();
                Assert.IsTrue(terminal.gameObject.activeInHierarchy);
                Assert.AreSame(objects.OfType<LightingCircuit>().Single(), new SerializedObject(terminal).FindProperty("circuit").objectReferenceValue);
                var panels = objects.OfType<ServicePanel>().ToArray();
                Assert.AreEqual(2, panels.Length);
                foreach (var panel in panels)
                {
                    var calls = new SerializedObject(panel).FindProperty("onUse.m_PersistentCalls.m_Calls");
                    Assert.AreEqual(1, calls.arraySize);
                    Assert.IsNotNull(calls.GetArrayElementAtIndex(0).FindPropertyRelative("m_Target").objectReferenceValue);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
