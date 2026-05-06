using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using TMPro;
using System;
using NUnit.Framework;

public class ChatCompilationManagerModularFiltered : MonoBehaviour
{

    public ContentFilter filter;
    public Builder builder;
    public GameObject roslynCompiler;
    public Inspector inspector;
    public DebuggerGPT debugger;
    public APIManager skillLibrary;
    public Planner planner;
    public SceneParser sceneAnalyzer;
    public TextMeshPro refinedInput;
    private bool refined;
    public List<string> error_messages = new List<string>();
    //public List<string> error_messages_for_exp = new List<string>(); //used for experiments only
    public MetaPrompts listMetaPrompts;
    public FuzzyModels fuzzyModels;
    public TMP_InputField output_window;
    public VeriRenderLLMRBridge veriRenderBridge;

    private const string TsgtPromptVersionMarker = "VeriRender-GS TSGT JSON Builder v2";
    private const string DefaultTsgtJsonBuilderPrompt =
        "You are the VeriRender-GS TSGT JSON Builder v2. Convert one Unity/VR scene editing instruction into one JSON object only.\n" +
        "Return valid JSON only. Do not return markdown, explanation, natural language, or C# code.\n" +
        "Required top-level fields: intent, operation, target, category, color, spatial_relation, anchor, direction, scale, animation, raw_text, target_objects.\n" +
        "Use null for unknown optional scalar fields and [] for no target_objects.\n" +
        "Allowed operations: add_object, move_object, remove_object, place_relative, group_objects, modify_material, modify_light, apply_style, set_postprocess, set_lod, edit_gaussian_color, add_gaussian_proxy, remove_gaussian_roi, repair_gaussian_roi, set_gaussian_interaction, undo, rollback_object, preserve_state, none.\n" +
        "Allowed intents: create_object, move_object, delete_object, place_relative, group_objects, modify_material, modify_light, apply_style, set_postprocess, set_lod, gaussian_edit, consistency_edit, unknown.\n" +
        "Known object categories: room, floor, wall, window, door, desk, chair, sofa, bookshelf, coffee_table, ceiling_light, desk_lamp, floor_lamp, lamp, rug, plant, picture_frame, book, cup, cube, sphere, cylinder, group.\n" +
        "Use target as the primary object reference and anchor as the relation reference. Use target_objects only for multi-object operations or collection references.\n" +
        "Do not invent final object IDs such as desk_01 unless the user explicitly gives one. Use aliases like desk, chair, sofa, lights, furniture; the SceneGraph resolver will map them.\n" +
        "Mapping rules:\n" +
        "- create/generate/add a concrete object -> operation add_object, intent create_object, category is the concrete object, target is empty/null.\n" +
        "- create/generate/add X near/next to/on/under/behind/in front of Y -> operation add_object, intent create_object, category X, target empty/null, anchor Y, spatial_relation near/next_to/on/under/behind/in_front_of. Do not drop the relation fields.\n" +
        "- move X left/right/up/down/forward/back -> operation move_object, intent move_object, target X, direction left/right/up/down/forward/back.\n" +
        "- put/place/move X near/next to/on/under/behind/in front of Y -> operation place_relative, intent place_relative, target X, anchor Y, spatial_relation near/next_to/on/under/behind/in_front_of.\n" +
        "- delete/remove X -> operation remove_object, intent delete_object, target X. Never output delete_object as operation.\n" +
        "- group X and Y, group X Y Z, group all furniture -> operation group_objects, intent group_objects, category group, target_objects contains every member or collection reference.\n" +
        "- change/recolor/set material of X -> operation modify_material, intent modify_material, target X, color/material/style in color.\n" +
        "- make lights warm/bright/dim/night -> operation modify_light, intent modify_light, target lights, category light, color/style in color.\n" +
        "- make the room warm/scifi/night/dusk style -> operation apply_style or set_postprocess, target room, color/style in color.\n" +
        "- set X low/high detail -> operation set_lod, intent set_lod, target X, category low/high or style.\n" +
        "- Gaussian/3DGS local color edit -> operation edit_gaussian_color, intent gaussian_edit, target object or ROI, color required.\n" +
        "- add Gaussian proxy -> operation add_gaussian_proxy, intent gaussian_edit, target object.\n" +
        "- remove/delete Gaussian ROI -> operation remove_gaussian_roi, intent gaussian_edit, target object or ROI.\n" +
        "- repair/fill/fix Gaussian ROI -> operation repair_gaussian_roi, intent gaussian_edit, target object or ROI.\n" +
        "- make object interactive/collidable in GS -> operation set_gaussian_interaction, intent gaussian_edit, target object.\n" +
        "- undo last edit -> operation undo, intent consistency_edit.\n" +
        "- rollback/reset X to last valid state -> operation rollback_object, intent consistency_edit, target X.\n" +
        "- preserve/keep current state of X -> operation preserve_state, intent consistency_edit, target X.\n" +
        "Forbidden mappings:\n" +
        "- Never use add_object with category furniture to group existing furniture.\n" +
        "- Never use modify_material for lights or lighting commands; use modify_light.\n" +
        "- Never use add_object for grouping, undo, style, lighting, or deletion.\n" +
        "- Never use operation none when a listed operation applies.\n" +
        "Examples:\n" +
        "{\"intent\":\"create_object\",\"operation\":\"add_object\",\"target\":null,\"category\":\"red cube\",\"color\":\"red\",\"spatial_relation\":null,\"anchor\":null,\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"create a red cube\",\"target_objects\":[]}\n" +
        "{\"intent\":\"create_object\",\"operation\":\"add_object\",\"target\":null,\"category\":\"desk\",\"color\":null,\"spatial_relation\":\"near\",\"anchor\":\"window\",\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"create a desk near the window\",\"target_objects\":[\"window\"]}\n" +
        "{\"intent\":\"place_relative\",\"operation\":\"place_relative\",\"target\":\"chair\",\"category\":null,\"color\":null,\"spatial_relation\":\"next_to\",\"anchor\":\"desk\",\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"move the chair next to the desk\",\"target_objects\":[\"chair\",\"desk\"]}\n" +
        "{\"intent\":\"group_objects\",\"operation\":\"group_objects\",\"target\":\"desk\",\"category\":\"group\",\"color\":null,\"spatial_relation\":null,\"anchor\":\"chair\",\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"group desk and chair\",\"target_objects\":[\"desk\",\"chair\"]}\n" +
        "{\"intent\":\"modify_light\",\"operation\":\"modify_light\",\"target\":\"lights\",\"category\":\"light\",\"color\":\"warm\",\"spatial_relation\":null,\"anchor\":null,\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"make the lights warm\",\"target_objects\":[\"lights\"]}\n" +
        "{\"intent\":\"consistency_edit\",\"operation\":\"undo\",\"target\":null,\"category\":null,\"color\":null,\"spatial_relation\":null,\"anchor\":null,\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"undo last edit\",\"target_objects\":[]}";

    public bool use_filter;
    public bool use_inspector;
    public bool use_skillLibrary;
    //public bool use_planner;
    public bool use_sceneAnalyzer;
    public bool use_debugger;
    public bool use_fuzzyModels;
    public bool use_demonstrations;
    public bool use_FeedBackLoop;
    public bool json_only_mode;
    public bool use_json_builder_prompt;
    [TextArea(18, 36)]
    public string json_builder_metaprompt =
        "You are the VeriRender-GS TSGT JSON Builder v2. Convert one Unity/VR scene editing instruction into one JSON object only.\n" +
        "Return valid JSON only. Do not return markdown, explanation, natural language, or C# code.\n" +
        "Required top-level fields: intent, operation, target, category, color, spatial_relation, anchor, direction, scale, animation, raw_text, target_objects.\n" +
        "Use null for unknown optional scalar fields and [] for no target_objects.\n" +
        "Allowed operations: add_object, move_object, remove_object, place_relative, group_objects, modify_material, modify_light, apply_style, set_postprocess, set_lod, edit_gaussian_color, add_gaussian_proxy, remove_gaussian_roi, repair_gaussian_roi, set_gaussian_interaction, undo, rollback_object, preserve_state, none.\n" +
        "Allowed intents: create_object, move_object, delete_object, place_relative, group_objects, modify_material, modify_light, apply_style, set_postprocess, set_lod, gaussian_edit, consistency_edit, unknown.\n" +
        "Known object categories: room, floor, wall, window, door, desk, chair, sofa, bookshelf, coffee_table, ceiling_light, desk_lamp, floor_lamp, lamp, rug, plant, picture_frame, book, cup, cube, sphere, cylinder, group.\n" +
        "Use target as the primary object reference and anchor as the relation reference. Use target_objects only for multi-object operations or collection references.\n" +
        "Do not invent final object IDs such as desk_01 unless the user explicitly gives one. Use aliases like desk, chair, sofa, lights, furniture; the SceneGraph resolver will map them.\n" +
        "Mapping rules:\n" +
        "- create/generate/add a concrete object -> operation add_object, intent create_object, category is the concrete object, target is empty/null.\n" +
        "- create/generate/add X near/next to/on/under/behind/in front of Y -> operation add_object, intent create_object, category X, target empty/null, anchor Y, spatial_relation near/next_to/on/under/behind/in_front_of. Do not drop the relation fields.\n" +
        "- move X left/right/up/down/forward/back -> operation move_object, intent move_object, target X, direction left/right/up/down/forward/back.\n" +
        "- put/place/move X near/next to/on/under/behind/in front of Y -> operation place_relative, intent place_relative, target X, anchor Y, spatial_relation near/next_to/on/under/behind/in_front_of.\n" +
        "- delete/remove X -> operation remove_object, intent delete_object, target X. Never output delete_object as operation.\n" +
        "- group X and Y, group X Y Z, group all furniture -> operation group_objects, intent group_objects, category group, target_objects contains every member or collection reference.\n" +
        "- change/recolor/set material of X -> operation modify_material, intent modify_material, target X, color/material/style in color.\n" +
        "- make lights warm/bright/dim/night -> operation modify_light, intent modify_light, target lights, category light, color/style in color.\n" +
        "- make the room warm/scifi/night/dusk style -> operation apply_style or set_postprocess, target room, color/style in color.\n" +
        "- set X low/high detail -> operation set_lod, intent set_lod, target X, category low/high or style.\n" +
        "- Gaussian/3DGS local color edit -> operation edit_gaussian_color, intent gaussian_edit, target object or ROI, color required.\n" +
        "- add Gaussian proxy -> operation add_gaussian_proxy, intent gaussian_edit, target object.\n" +
        "- remove/delete Gaussian ROI -> operation remove_gaussian_roi, intent gaussian_edit, target object or ROI.\n" +
        "- repair/fill/fix Gaussian ROI -> operation repair_gaussian_roi, intent gaussian_edit, target object or ROI.\n" +
        "- make object interactive/collidable in GS -> operation set_gaussian_interaction, intent gaussian_edit, target object.\n" +
        "- undo last edit -> operation undo, intent consistency_edit.\n" +
        "- rollback/reset X to last valid state -> operation rollback_object, intent consistency_edit, target X.\n" +
        "- preserve/keep current state of X -> operation preserve_state, intent consistency_edit, target X.\n" +
        "Forbidden mappings:\n" +
        "- Never use add_object with category furniture to group existing furniture.\n" +
        "- Never use modify_material for lights or lighting commands; use modify_light.\n" +
        "- Never use add_object for grouping, undo, style, lighting, or deletion.\n" +
        "- Never use operation none when a listed operation applies.\n" +
        "Examples:\n" +
        "{\"intent\":\"create_object\",\"operation\":\"add_object\",\"target\":null,\"category\":\"red cube\",\"color\":\"red\",\"spatial_relation\":null,\"anchor\":null,\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"create a red cube\",\"target_objects\":[]}\n" +
        "{\"intent\":\"create_object\",\"operation\":\"add_object\",\"target\":null,\"category\":\"desk\",\"color\":null,\"spatial_relation\":\"near\",\"anchor\":\"window\",\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"create a desk near the window\",\"target_objects\":[\"window\"]}\n" +
        "{\"intent\":\"place_relative\",\"operation\":\"place_relative\",\"target\":\"chair\",\"category\":null,\"color\":null,\"spatial_relation\":\"next_to\",\"anchor\":\"desk\",\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"move the chair next to the desk\",\"target_objects\":[\"chair\",\"desk\"]}\n" +
        "{\"intent\":\"group_objects\",\"operation\":\"group_objects\",\"target\":\"desk\",\"category\":\"group\",\"color\":null,\"spatial_relation\":null,\"anchor\":\"chair\",\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"group desk and chair\",\"target_objects\":[\"desk\",\"chair\"]}\n" +
        "{\"intent\":\"modify_light\",\"operation\":\"modify_light\",\"target\":\"lights\",\"category\":\"light\",\"color\":\"warm\",\"spatial_relation\":null,\"anchor\":null,\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"make the lights warm\",\"target_objects\":[\"lights\"]}\n" +
        "{\"intent\":\"consistency_edit\",\"operation\":\"undo\",\"target\":null,\"category\":null,\"color\":null,\"spatial_relation\":null,\"anchor\":null,\"direction\":null,\"scale\":null,\"animation\":null,\"raw_text\":\"undo last edit\",\"target_objects\":[]}";


    private string sceneForInput = "";
    private string libraryForInput = "";
    private string fuzzyModelsForInput = "";
    private string firstTransformRelevantObject = "";

    private int modularCallCount = 0;

    // this is where all the feedback scripts will be (added one by one)]

    // public MovementFeedback movementFeedback; 

    void Start()
    {
        SetMetaprompts(); // these are configurated during Awake() in MetaPrompts.cs
        Application.logMessageReceived += OnLogMessageReceived;
        
    }


    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ClearRecordedErrorMessages();
            modularCallCount++;
            RunFramework();
        }

        if (Input.GetKeyDown(KeyCode.RightAlt))
        {
            Chat_with_Planner();
        }
    }

    async void Chat_with_Planner()
    {
        await planner.ConverseWithUser(planner.input_TMP.text);
    }

    async void RunFramework()
    {
        //if (use_planner)
        //{
        //    await RunPlanner();
        //}
        if (use_filter)
        {
            await RunContentFilter();
        }
        
   
        string user_input = builder.input_TMP.text;
        refinedInput.text = "Instruction: " + user_input;

        builder.DisplayProcessingStatusText();

        if (use_sceneAnalyzer)
        {
            await RunSA(user_input);
        }

        if (use_skillLibrary)
        {
            await RunSkillLibrary(user_input);
        }

        if (use_fuzzyModels)
        {
            await RunFuzzyModels(user_input);
        }
        
        // if(use_FeedBackLoop)
        // {
        //     string task_type = "motion"; 
        //     await RunFeedbackStepOne(user_input, task_type); // update with some information about the transform?
        // }
        // only call this if it is the first time it is being called

        //if (modularCallCount <= 1)
        //{
        //    Debug.Log("set prompt true");
        //    await SetBuilderMetaPrompt();
        //}
            
        SetBuilderInput(refinedInput.text);
        //await SetBuilderInput(user_input);

        //builder.DisplayProcessingStatusText();

        // if (use_FeedBackLoop)
        // {
        //     RunFeedback();
        // }
        // else
        // {
        await WriteAndExecuteCode();
        // }

        builder.DisplayProcessingFinishedStatusText();
    }



    public async Task RunFrameworkWithInputAsyncForExperiment(string user_request)
    {
        

        output_window.text = "Prompt: " + user_request;
        builder.input_TMP.text = user_request;

        if (use_filter)
        {
            await RunContentFilter();
        }

        string user_input = builder.input_TMP.text;
        refinedInput.text = "Instruction: " + user_input;

        builder.DisplayProcessingStatusText();

        if (use_sceneAnalyzer)
        {
            await RunSA(user_input);
        }

        if (use_skillLibrary)
        {
            await RunSkillLibrary(user_input);
        }

        if (use_fuzzyModels)
        {
            await RunFuzzyModels(user_input);
        }

        // if(use_FeedBackLoop)
        // {
        //     string task_type = "motion"; 
        //     await RunFeedbackStepOne(user_input, task_type); // update with some information about the transform?
        // }
        // only call this if it is the first time it is being called


        //if (modularCallCount <= 1)
        //{
        //    Debug.Log("set prompt true");
        //    await SetBuilderMetaPrompt();
        //}


        SetBuilderInput(refinedInput.text);
        //await SetBuilderInput(user_input);

        //builder.DisplayProcessingStatusText();

        // if (use_FeedBackLoop)
        // {
        //     RunFeedback();
        // }
        // else
        // {
        await WriteAndExecuteCode();
        // }

        builder.DisplayProcessingFinishedStatusText();
    }

    async Task WriteAndExecuteCode(){

        if (json_only_mode)
        {
            await RunBuilder();
            Debug.Log("JSON-only mode enabled; skipping Inspector, Debugger, Roslyn compile, and Unity execution.");
            Debug.Log("Builder JSON output length: " + (builder.output == null ? 0 : builder.output.Length));
            if (output_window != null)
            {
                output_window.text = builder.output;
            }
            if (veriRenderBridge != null)
            {
                veriRenderBridge.ExecuteBuilderJson(builder.output, builder.input_TMP.text);
            }
            return;
        }

        if (use_debugger && use_inspector)
        {
            await RunDebugger(() => RunInspector(() => RunBuilder()));
        }
        else if (use_debugger)
        {
            await RunDebugger(() => RunBuilder());
        }
        else if(use_inspector)
        {
            await RunInspector(() => RunBuilder());
            Compile();
        }
        else
        {
            await RunBuilder();
            Compile();
        }

    }



    // async Task RunFeedbackStepOne(string user_input, string task_type)
    // {
        
    //     if(task_type == "motion")
    //     {
    //         Debug.Log("Running Motion Feedback First Step...");
    //         string object_name = "";
            
    //         if (use_sceneAnalyzer)
    //         {
                
    //                 await movementFeedback.GetObjectFromSA(sceneForInput);
    //                 string objectname = movementFeedback.objectName;
    //                 if(objectname != "null"){
    //                     Debug.Log("****" + objectname + "****");
    //                     await movementFeedback.GetOriginalState();
    //                     firstTransformRelevantObject = "Transform of Relevant Object: " + movementFeedback.initialActionState;
    //                 }

    //         }
    //         else
    //         {
    //             Debug.Log("The feedback loop benefits from the Scene Analyzer. Please enable it or manually in the code: object_name");

    //         }

    //     }
       

    //     // await call to feedback for specific task (starting with animation)
    //     // inside that get the transforms (original and after), understand the world view 
    //     // perhaps consider the user's feedback 
    //     // then run the comparison gate, 
    //     // the GPT that determines what has occurred
    //     // which obtains the initial state and the state after the code has been executed
    //     // then run the event and compare with the original user prompt 
    //     // make an example with feedback (the intuitive physics example )


    // }

    async Task RunContentFilter()
    {
        Debug.Log("Now running filter");

        await filter.FilterInput();
        builder.input_TMP.text = filter.output;


    }
    async Task RunPlanner()
    {
        Debug.Log("Now running Planner");
  
        await planner.ConverseWithUser(planner.input_TMP.text);
    }

    async Task RunSA(string user_input)
    {
        Debug.Log("Now running Scene Analyzer");
        await sceneAnalyzer.AnalyzeSceneAsync(user_input);
        sceneForInput = "Scene: " + sceneAnalyzer.chatbot.output + '\n';
   
    }

    async Task RunSkillLibrary(string user_input)
    {
        Debug.Log("Now running Skill Library");
        await skillLibrary.AnalyzeInput(user_input);
        string apiString = skillLibrary.apiRefToBuilder;
        libraryForInput = "Library: \n" + apiString;
    }

    async Task RunFuzzyModels(string user_input)
    {
        Debug.Log("Now running Fuzzy Models");
        await fuzzyModels.StageOne(user_input);
        await fuzzyModels.StageTwo(user_input);
        fuzzyModelsForInput = "Fuzzy world model for object: " + fuzzyModels.finalFuzzyModel + '\n';
   
    }

    //async Task SetBuilderMetaPrompt()
    void SetMetaprompts()
    {
        Debug.Log("Now updating the Builder's MetaPrompt");

        if (use_json_builder_prompt)
        {
            builder.SetMetapromptAndClearHistory(GetActiveJsonBuilderPrompt());
            return;
        }
        
        // zero-shot. This is used as a baseline.
        if (!use_demonstrations)
        {
            builder.SetMetapromptAndClearHistory(listMetaPrompts.builder_zero_shot_metaprompt);
        }
        else if (use_sceneAnalyzer && use_skillLibrary)
        {
            //await builder.SetMetaPrompt(listMetaPrompts.builder_SceneAnalyzer_SkillLibrary_metaprompt);
            builder.SetMetapromptAndClearHistory(listMetaPrompts.builder_SceneAnalyzer_SkillLibrary_metaprompt);
            inspector.SetMetapromptAndClearHistory(listMetaPrompts.inspector_SkillLibrary_metaprompt);
        }
        else if(use_sceneAnalyzer)
        {
            //await builder.SetMetaPrompt(listMetaPrompts.builder_SceneAnalyzer_metaprompt);
            builder.SetMetapromptAndClearHistory(listMetaPrompts.builder_SceneAnalyzer_metaprompt);
            inspector.SetMetapromptAndClearHistory(listMetaPrompts.inspector_base_metaprompt);
        }

        // Note: for the following two cases, the metaprompts for the inspector is not set.
        // This is because you shouldn't use the inspector without the scene analyzer - it won't be able to check for a wide range of runtime errors
        else if (use_skillLibrary)
        {
            //await builder.SetMetaPrompt(listMetaPrompts.builder_SkillLibrary_metaprompt);
            builder.SetMetapromptAndClearHistory(listMetaPrompts.builder_SkillLibrary_metaprompt);
        }
        else
        {
            //await builder.SetMetaPrompt(listMetaPrompts.builder_Base_metaprompt);
            builder.SetMetapromptAndClearHistory(listMetaPrompts.builder_Base_metaprompt);
        }

        if (use_fuzzyModels)
        {
            builder.metaprompt += listMetaPrompts.builder_FuzzyModelsAddition_metaprompt;
        }

    }

    private string GetActiveJsonBuilderPrompt()
    {
        if (string.IsNullOrWhiteSpace(json_builder_metaprompt) || !json_builder_metaprompt.Contains(TsgtPromptVersionMarker))
        {
            json_builder_metaprompt = DefaultTsgtJsonBuilderPrompt;
            Debug.Log("VeriRender-GS refreshed serialized JSON builder prompt to TSGT Builder Prompt v1.");
        }

        return json_builder_metaprompt;
    }

    //async Task SetBuilderInput(string user_input)
    void SetBuilderInput(string user_input)
    {
        refinedInput.text =  firstTransformRelevantObject + "\n" + libraryForInput + '\n' + sceneForInput + '\n' + fuzzyModelsForInput + user_input;

    }

    string SetInspectorInput(string code)
    {
        string ret = "";
        ret += sceneForInput + '\n';
        ret += libraryForInput + '\n';
        ret += "Code: " + code;

        return ret;
    }

    async Task RunBuilder()
    {
        Debug.Log("Now running Code Builder");
        await builder.WriteCode();
    }

    async Task RunInspector(Func<Task> builderCall)
    {
        Debug.Log("Now running Inspector");
      
        for (int i = 0; i < inspector.max_inspection_count; i++)
        {
            Debug.Log("Inspection #" + i);
         
            await builderCall?.Invoke();
    
            string generated_code = builder.output;

            //string inspector_input = inspector.PrepareInspectorInput(sceneAnalyzer.chatbot.output, generated_code);
            string inspector_input = SetInspectorInput(generated_code);

            await inspector.SendNewChatWithInput(inspector_input);
       
            string inspector_suggestion = inspector.ParseInspectionResult(generated_code, builder.IsMemoryless());

            if (inspector.inspection_done)
            {
                Debug.Log("Broke OUT");
                break;
            }
        
            builder.ReceiveInspectorSuggestion(inspector_suggestion);
        }
    }

    async Task RunDebugger(Func<Task> inspectorOrBuilderCall)
    {
        Debug.Log("Now running Debugger");

        if(debugger.max_debugging_count > 0)
        {
            for (int j = 0; j < debugger.max_debugging_count; j++)
            {
                try
                {
                    //ClearRecordedErrorMessages(); 
                    await inspectorOrBuilderCall?.Invoke();
                
                    Compile();
                
                    break;
                }
                catch (System.Exception e)
                {
                    Debug.LogError(e.Message);
                    string all_errors = ConcatenateErrorMessages();
                    string generated_code = builder.output;
                    refinedInput.text = debugger.ParseDebuggerResultSimple(generated_code, all_errors, builder.IsMemoryless());
                    ClearRecordedErrorMessages();
                }
            }

        }
        else{
            Debug.Log("DEBUGGER COUNT IS NOT > 0. UPDATE AND RERUN.");
        }
     
       
    }


    void Compile()
    {
        Debug.Log("Now running Compiler");
        roslynCompiler.GetComponent<CompileCompletionsWithReferences>().RunCode();
    }

    private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    {

        if (type == LogType.Error || type == LogType.Exception)
        {
           
            error_messages.Add(condition);
        }
    }

    public void ClearRecordedErrorMessages()
    {
        error_messages = new List<string>();
    }

    public string ConcatenateErrorMessages()
    {
        string all_errors = "";
        foreach (string error in error_messages)
        {
            all_errors += error + "; ";
        }
        return all_errors;
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= OnLogMessageReceived;
    }

    public void ToggleSL(bool value)
    {
        use_skillLibrary = value;
        SetMetaprompts(); // reset metaprompts
    }

    public void ToggleInspector(bool value)
    {
        use_inspector = value;
        use_debugger = value;
        SetMetaprompts(); // reset metaprompts
    }
}
