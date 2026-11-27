package main

import (
	"encoding/json"
	"flag"
	"fmt"
	"os"

	"github.com/oguzpaksoy/llm-eval-go/internal/eval"
)

func main() {
	expectedPath := flag.String("expected", "", "JSONL file with id and expected values")
	predictionsPath := flag.String("predictions", "", "JSONL file with id and actual values")
	outputPath := flag.String("out", "", "write JSON report to this file (default: stdout)")
	failBelow := flag.Float64("fail-below", -1, "exit 1 when normalized match rate is below this value (0..1)")
	flag.Parse()

	if *expectedPath == "" || *predictionsPath == "" {
		fmt.Fprintln(os.Stderr, "usage: llm-eval -expected expected.jsonl -predictions predictions.jsonl [-out report.json] [-fail-below 0.8]")
		os.Exit(2)
	}
	if *failBelow < -1 || *failBelow > 1 {
		fmt.Fprintln(os.Stderr, "-fail-below must be between 0 and 1")
		os.Exit(2)
	}
	expected, err := eval.ReadJSONL(*expectedPath)
	if err != nil { fatal(err) }
	predictions, err := eval.ReadJSONL(*predictionsPath)
	if err != nil { fatal(err) }
	summary, err := eval.Evaluate(expected, predictions)
	if err != nil { fatal(err) }

	encoded, err := json.MarshalIndent(summary, "", "  ")
	if err != nil { fatal(err) }
	if *outputPath == "" {
		fmt.Println(string(encoded))
	} else if err := os.WriteFile(*outputPath, append(encoded, '\n'), 0644); err != nil {
		fatal(fmt.Errorf("write report: %w", err))
	}
	if *failBelow >= 0 && summary.NormalizedRate < *failBelow { os.Exit(1) }
}

func fatal(err error) { fmt.Fprintln(os.Stderr, "llm-eval:", err); os.Exit(2) }
