package eval

import (
	"bufio"
	"encoding/json"
	"fmt"
	"io"
	"os"
	"strings"
)

type Record struct {
	ID       string          `json:"id"`
	Expected json.RawMessage `json:"expected"`
	Actual   json.RawMessage `json:"actual,omitempty"`
}

type CaseResult struct {
	ID             string `json:"id"`
	ExactMatch     bool   `json:"exact_match"`
	NormalizedMatch bool  `json:"normalized_match"`
	ExpectedValid  bool   `json:"expected_json_valid"`
	ActualValid    bool   `json:"actual_json_valid"`
	Error          string `json:"error,omitempty"`
}

type Summary struct {
	Total             int          `json:"total"`
	Matched           int          `json:"exact_match_count"`
	NormalizedMatched int          `json:"normalized_match_count"`
	Missing           int          `json:"missing_predictions"`
	InvalidJSON       int          `json:"invalid_json_outputs"`
	ExactMatchRate    float64      `json:"exact_match_rate"`
	NormalizedRate    float64      `json:"normalized_match_rate"`
	Cases             []CaseResult `json:"cases"`
}

func ReadJSONL(path string) ([]Record, error) {
	file, err := os.Open(path)
	if err != nil { return nil, fmt.Errorf("open %s: %w", path, err) }
	defer file.Close()

	var records []Record
	scanner := bufio.NewScanner(file)
	scanner.Buffer(make([]byte, 64*1024), 4*1024*1024)
	lineNo := 0
	for scanner.Scan() {
		lineNo++
		line := strings.TrimSpace(scanner.Text())
		if line == "" || strings.HasPrefix(line, "#") { continue }
		var record Record
		if err := json.Unmarshal([]byte(line), &record); err != nil {
			return nil, fmt.Errorf("%s:%d: invalid record: %w", path, lineNo, err)
		}
		if strings.TrimSpace(record.ID) == "" { return nil, fmt.Errorf("%s:%d: id is required", path, lineNo) }
		if len(record.Expected) == 0 && len(record.Actual) == 0 { return nil, fmt.Errorf("%s:%d: expected or actual is required", path, lineNo) }
		records = append(records, record)
	}
	if err := scanner.Err(); err != nil && err != io.EOF { return nil, fmt.Errorf("read %s: %w", path, err) }
	return records, nil
}

// Evaluate compares prediction records with expected records by stable ID.
func Evaluate(expected, predictions []Record) (Summary, error) {
	want := make(map[string]json.RawMessage, len(expected))
	for _, record := range expected {
		if _, exists := want[record.ID]; exists { return Summary{}, fmt.Errorf("duplicate expected id %q", record.ID) }
		if len(record.Expected) == 0 { return Summary{}, fmt.Errorf("expected record %q has no expected value", record.ID) }
		want[record.ID] = record.Expected
	}
	got := make(map[string]json.RawMessage, len(predictions))
	for _, record := range predictions {
		if _, exists := got[record.ID]; exists { return Summary{}, fmt.Errorf("duplicate prediction id %q", record.ID) }
		if len(record.Actual) == 0 { return Summary{}, fmt.Errorf("prediction %q has no actual value", record.ID) }
		got[record.ID] = record.Actual
	}

	summary := Summary{Total: len(want), Cases: make([]CaseResult, 0, len(want))}
	for _, record := range expected {
		expectedValue := want[record.ID]
		actualValue, exists := got[record.ID]
		result := CaseResult{ID: record.ID, ExpectedValid: json.Valid(expectedValue), ActualValid: exists && json.Valid(actualValue)}
		if !exists {
			result.Error = "prediction missing"
			summary.Missing++
		} else {
			result.ExactMatch = string(expectedValue) == string(actualValue)
			result.NormalizedMatch = normalize(expectedValue) == normalize(actualValue)
			if !result.ActualValid { result.Error = "prediction is not valid JSON"; summary.InvalidJSON++ }
			if result.ExactMatch { summary.Matched++ }
			if result.NormalizedMatch { summary.NormalizedMatched++ }
		}
		summary.Cases = append(summary.Cases, result)
	}
	if summary.Total > 0 {
		summary.ExactMatchRate = float64(summary.Matched) / float64(summary.Total)
		summary.NormalizedRate = float64(summary.NormalizedMatched) / float64(summary.Total)
	}
	return summary, nil
}

func normalize(raw json.RawMessage) string {
	var value any
	if err := json.Unmarshal(raw, &value); err != nil { return strings.TrimSpace(string(raw)) }
	encoded, err := json.Marshal(value)
	if err != nil { return strings.TrimSpace(string(raw)) }
	return string(encoded)
}
