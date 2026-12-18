> Reused from `practical-workshop-materials/04-workshop-skills/tasks/skills-task2.md`.
> Update for this cohort: Keep the skill body short; move examples to a reference file the skill loads on demand.

## 2. FIRST Skill: Create Unit Testing Skill

Create `skills/unit-tests-FIRST.md` defining FIRST principles for unit testing:
- **Fast**: Tests should run quickly  
- **Independent**: Tests should not depend on each other
- **Repeatable**: Tests should produce consistent results in any environment
- **Self-validating**: Tests should have clear pass/fail outcomes
- **Timely**: Tests should be written alongside or before the code

---

# FIRST Unit Testing Skill

Create a skill file that defines best practices for unit testing based on FIRST principles. This skill should be referenced by the Unit Test Generator agent to ensure all generated tests follow these standards.

**Requirements**:

1. **Create the FIRST skill file** at `skills/unit-tests-FIRST.md`:
   - Define each FIRST principle with clear explanations
   - Provide examples of good vs. bad test patterns
   - Include guidelines for test structure, naming conventions, and assertions
   - Specify that tests should only be generated for changed/new code

2. **Reference from agent**:
   - The Unit Test Generator agent must use this skill to guide test generation
   - Tests generated should strictly follow FIRST principles
   - Agent should validate that generated tests are Fast, Independent, Repeatable, Self-validating, and Timely

3. **Deliverables**:
   - FIRST skill file created and placed in repository
   - Tests generated only for changed code
   - All tests satisfy FIRST criteria
   - Tests run successfully and results recorded
   - Submit: test-report file and test files

**Success Criteria**:
- ✅ FIRST skill created and properly documented
- ✅ Tests only generated for changed/new code
- ✅ All generated tests satisfy FIRST principles
- ✅ Tests execute successfully with results recorded
- ✅ test-report and test files submitted
